using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface INexoTradeService
    {
        Task<ManagerTradingViewModel> GetTradingDashboardAsync();
        Task<int> ImportCsvStreamAsync(Stream stream);
    }

    public class NexoTradeService : INexoTradeService
    {
        private readonly ApplicationDbContext _context;

        public NexoTradeService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<ManagerTradingViewModel> GetTradingDashboardAsync()
        {
            var nexoTrades = await _context.NexoTrades
                .AsNoTracking()
                .ToListAsync();

            var fundingTrades = nexoTrades.Where(t => t.Type == "FUNDING_FEE").ToList();
            var pnlTrades = nexoTrades.Where(t => t.Type == "REALIZED_PNL").ToList();

            var winningTrades = pnlTrades.Count(t => t.Amount > 0);
            var losingTrades = pnlTrades.Count(t => t.Amount <= 0);

            return new ManagerTradingViewModel
            {
                TotalFundingCosts = fundingTrades.Sum(t => t.Amount),
                TotalPositiveFunding = fundingTrades.Where(t => t.Amount > 0).Sum(t => t.Amount),
                TotalNegativeFunding = fundingTrades.Where(t => t.Amount < 0).Sum(t => t.Amount),
                TotalRealizedPnL = pnlTrades.Sum(t => t.Amount),
                WinningTrades = winningTrades,
                LosingTrades = losingTrades,
                WinRate = pnlTrades.Count > 0 ? (decimal)winningTrades / pnlTrades.Count * 100m : 0m,
                RecentTrades = nexoTrades.OrderByDescending(t => t.Timestamp).Take(25).ToList()
            };
        }

        public async Task<int> ImportCsvStreamAsync(Stream stream)
        {
            var parsed = new List<NexoTrade>();
            using (var reader = new StreamReader(stream))
            {
                bool isFirstLine = true;
                while (!reader.EndOfStream)
                {
                    var line = await reader.ReadLineAsync();
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    if (isFirstLine)
                    {
                        isFirstLine = false;
                        continue;
                    }

                    var parts = line.Split(',');
                    if (parts.Length < 11) continue;

                    var type = parts[3]?.Trim();
                    if (type != "REALIZED_PNL" && type != "FUNDING_FEE") continue;

                    var txId = parts[0]?.Trim() ?? string.Empty;
                    if (string.IsNullOrEmpty(txId)) continue;

                    decimal.TryParse(parts[6]?.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amount);
                    long.TryParse(parts[1]?.Trim(), out long msTimestamp);

                    parsed.Add(new NexoTrade
                    {
                        TransactionId = txId,
                        Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(msTimestamp),
                        Symbol = parts[2]?.Trim() ?? string.Empty,
                        Type = type,
                        Amount = amount,
                        Asset = parts[8]?.Trim() ?? string.Empty,
                        Side = parts[9]?.Trim() ?? string.Empty,
                        DealId = parts[10]?.Trim() ?? string.Empty
                    });
                }
            }

            if (parsed.Count == 0) return 0;

            // Single batch query into a HashSet instead of per-row AnyAsync (eliminates N+1)
            var candidateIds = parsed.Select(t => t.TransactionId).Distinct().ToList();
            var existingIds = await _context.NexoTrades
                .AsNoTracking()
                .Where(t => candidateIds.Contains(t.TransactionId))
                .Select(t => t.TransactionId)
                .ToHashSetAsync();

            var newTrades = parsed
                .Where(t => existingIds.Add(t.TransactionId))
                .ToList();

            if (newTrades.Count > 0)
            {
                _context.NexoTrades.AddRange(newTrades);
                await _context.SaveChangesAsync();
            }

            return newTrades.Count;
        }
    }
}
