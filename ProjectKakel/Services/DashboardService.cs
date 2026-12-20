using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Services;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace ProjectKakel.Services
{
    public interface IDashboardService
    {
        // UI & Analytics
        Task<DashboardViewModel> GetDashboardViewModelAsync(ApplicationUser user);
        
        // Legacy/CRUD Data access
        Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync();
        Task<ApplicationUser?> GetDetailsAsync(string id);
        Task<IEnumerable<Transactions>> GetTransactionHistoryAsync(string userId);
        Task<IEnumerable<Financials>> GetFinancialsAsync();
        Task<IEnumerable<GraphDataDto>> GetGraphDataAsync();
        
        Task<ApplicationUser?> CreateUserAsync(ApplicationUser user);
        Task<ApplicationUser?> UpdateUserAsync(ApplicationUser user);
        Task<bool> DeleteUserAsync(string userId);
        
        Task<Transactions?> CreateTransactionAsync(Transactions transaction);
        Task<Transactions?> UpdateTransactionAsync(Transactions transaction);
        Task<bool> DeleteTransactionAsync(int transactionId);
        
        Task<Financials?> CreateFinancialRecordAsync(Financials financial);
        Task<Financials?> UpdateFinancialRecordAsync(Financials financial);
        Task<bool> DeleteFinancialRecordAsync(int financialId);
    }

    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;
        private readonly IPriceOracleService _oracle;
        private readonly IRiskAnalyticsService _risk;
        private readonly IDistributedCache _cache;
        private readonly ILogger<DashboardService> _logger;

        public DashboardService(
            ApplicationDbContext context,
            IPriceOracleService oracle,
            IRiskAnalyticsService risk,
            IDistributedCache cache,
            ILogger<DashboardService> logger)
        {
            _context = context;
            _oracle = oracle;
            _risk = risk;
            _cache = cache;
            _logger = logger;
        }

        public async Task<DashboardViewModel> GetDashboardViewModelAsync(ApplicationUser user)
        {
            _logger.LogDebug("Building dashboard view model for user {UserId}", user.Id);

            // Growth chart
            var rawGrowthData = await _context.InvestmentGrowths
                .AsNoTracking()
                .Where(g => g.ApplicationUserId == user.Id)
                .OrderByDescending(g => g.Date)
                .Take(30)
                .Select(g => new { g.Date, g.InvestedBalance })
                .ToListAsync();
            
            var growthData = rawGrowthData
                .OrderBy(g => g.Date)
                .Select(g => new { 
                    Label = g.Date.ToString("MMM dd"), 
                    Value = g.InvestedBalance 
                })
                .ToList();

            // Category breakdown
            var categoryBreakdown = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == user.Id && t.Amount.HasValue)
                .GroupBy(t => t.TransactionCategory != null ? t.TransactionCategory.CategoryName : "Other")
                .Select(g => new { 
                    Label = g.Key ?? "Other", 
                    Total = g.Sum(t => t.Amount ?? 0) 
                })
                .OrderByDescending(x => x.Total)
                .ToListAsync();

            // Recent Transactions
            var recentTransactions = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == user.Id)
                .OrderByDescending(t => t.Date)
                .Take(8)
                .Select(t => new RecentTransaction
                {
                    Date        = t.Date,
                    Type        = t.Type.ToString(),
                    Category    = t.TransactionCategory != null ? (t.TransactionCategory.CategoryName ?? "Other") : "Other",
                    Amount      = t.Amount ?? 0,
                    Status      = t.TransactionStatus != null ? (t.TransactionStatus.StatusName ?? "Unknown") : "Unknown",
                    Description = t.Description ?? ""
                })
                .ToListAsync();

            // Stats (single grouped query for Credit & Debit totals)
            var typeTotals = await _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == user.Id)
                .GroupBy(t => t.Type)
                .Select(g => new { Type = g.Key, Total = g.Sum(t => t.Amount ?? 0) })
                .ToListAsync();

            var totalEarned = typeTotals.FirstOrDefault(x => x.Type == TransactionType.Credit)?.Total ?? 0m;
            var totalSpent  = typeTotals.FirstOrDefault(x => x.Type == TransactionType.Debit)?.Total ?? 0m;

            var activeProjectsCount = await _context.Projects.AsNoTracking().CountAsync();

            // Yield History (bounded to last 90 entries for risk analytics)
            var recentYieldRows = await _context.YieldHistories
                .AsNoTracking()
                .Where(y => y.UserId == user.Id)
                .OrderByDescending(y => y.Timestamp)
                .Take(90)
                .ToListAsync();

            var allYieldHistory = recentYieldRows.OrderBy(y => y.Timestamp).ToList();

            var yieldHistory = recentYieldRows
                .Take(10)
                .Select(y => new YieldRecord
                {
                    Timestamp = y.Timestamp,
                    Amount = y.YieldAmount,
                    BalanceAfter = y.NewBalance
                })
                .ToList();

            // ETH value & Risk profile
            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var ethValue = (user.EthereumBalance + user.StakedEthereum) * ethPrice;
            
            var riskProfile = _risk.CalculateRiskProfile(user.Id, allYieldHistory, 
                user.AvailableBalance + user.InvestedBalance + user.StakedVaultBalance + ethValue);

            var ethPnL = ethValue - user.EthereumCostBasisUsd;
            var ethPnLPercent = user.EthereumCostBasisUsd > 0 
                ? (double)(ethPnL / user.EthereumCostBasisUsd * 100) 
                : 0;

            return new DashboardViewModel
            {
                UserEmail        = user.Email ?? "",
                AvailableBalance = user.AvailableBalance,
                InvestedBalance  = user.InvestedBalance,
                TotalEarned      = totalEarned,
                TotalSpent       = totalSpent,
                ActiveProjects   = activeProjectsCount,
                GrowthLabels     = growthData.Select(g => g.Label).ToList(),
                GrowthValues     = growthData.Select(g => g.Value).ToList(),
                CategoryLabels   = categoryBreakdown.Select(c => c.Label).ToList(),
                CategoryAmounts  = categoryBreakdown.Select(c => c.Total).ToList(),
                RecentTransactions = recentTransactions,
                StakedVaultBalance = user.StakedVaultBalance,
                EthereumValueUsd = ethValue,
                EthereumPnL = ethPnL,
                EthereumPnLPercent = ethPnLPercent,
                YieldHistory = yieldHistory,
                RiskProfile = riskProfile
            };
        }

        // ==========================================
        // LEGACY / CRUD IMPLEMENTATION
        // ==========================================
        
        public async Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync() => await _context.Users.AsNoTracking().Include(u => u.Transactions).ToListAsync();
        public async Task<ApplicationUser?> GetDetailsAsync(string id) => await _context.Users.AsNoTracking().Include(u => u.Transactions).FirstOrDefaultAsync(u => u.Id == id);
        public async Task<IEnumerable<Transactions>> GetTransactionHistoryAsync(string userId) => await _context.Transactions.AsNoTracking().Where(t => t.UserId == userId).OrderBy(t => t.Date).ToListAsync();
        public async Task<IEnumerable<Financials>> GetFinancialsAsync() => await _context.Financials.AsNoTracking().OrderBy(f => f.ReportDate).ToListAsync();

        public async Task<IEnumerable<GraphDataDto>> GetGraphDataAsync()
        {
            const string cacheKey = "DashboardGraphData";
            var cachedBytes = await _cache.GetAsync(cacheKey);
            if (cachedBytes != null)
            {
                var cachedString = System.Text.Encoding.UTF8.GetString(cachedBytes);
                var deserialized = JsonSerializer.Deserialize<IEnumerable<GraphDataDto>>(cachedString);
                if (deserialized != null) return deserialized;
            }

            var graphData = await _context.Transactions
                .AsNoTracking()
                .GroupBy(t => t.TransactionCategory != null ? (t.TransactionCategory.CategoryName ?? "Unknown Category") : "Unknown Category")
                .Select(g => new GraphDataDto
                {
                    Category = g.Key ?? "Unknown Category",
                    TotalAmount = g.Sum(t => t.Amount ?? 0.0m)
                })
                .ToListAsync();

            var serializedData = JsonSerializer.Serialize(graphData);
            await _cache.SetAsync(cacheKey, System.Text.Encoding.UTF8.GetBytes(serializedData), new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) });

            return graphData;
        }

        public async Task<ApplicationUser?> CreateUserAsync(ApplicationUser user) { _context.Users.Add(user); await _context.SaveChangesAsync(); return user; }
        public async Task<ApplicationUser?> UpdateUserAsync(ApplicationUser user) { _context.Users.Update(user); await _context.SaveChangesAsync(); return user; }
        public async Task<bool> DeleteUserAsync(string userId) { var user = await _context.Users.FindAsync(userId); if (user == null) return false; _context.Users.Remove(user); await _context.SaveChangesAsync(); return true; }

        public async Task<Transactions?> CreateTransactionAsync(Transactions transaction) { _context.Transactions.Add(transaction); await _context.SaveChangesAsync(); return transaction; }
        public async Task<Transactions?> UpdateTransactionAsync(Transactions transaction) { _context.Transactions.Update(transaction); await _context.SaveChangesAsync(); return transaction; }
        public async Task<bool> DeleteTransactionAsync(int transactionId) { var transaction = await _context.Transactions.FindAsync(transactionId); if (transaction == null) return false; _context.Transactions.Remove(transaction); await _context.SaveChangesAsync(); return true; }

        public async Task<Financials?> CreateFinancialRecordAsync(Financials financial) { _context.Financials.Add(financial); await _context.SaveChangesAsync(); return financial; }
        public async Task<Financials?> UpdateFinancialRecordAsync(Financials financial) { _context.Financials.Update(financial); await _context.SaveChangesAsync(); return financial; }
        public async Task<bool> DeleteFinancialRecordAsync(int financialId) { var financial = await _context.Financials.FindAsync(financialId); if (financial == null) return false; _context.Financials.Remove(financial); await _context.SaveChangesAsync(); return true; }
    }
}
