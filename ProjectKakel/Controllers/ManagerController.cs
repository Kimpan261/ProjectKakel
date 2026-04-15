using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Collections.Generic;
using System;

namespace ProjectKakel.Controllers
{
    [Authorize(Roles = "Manager,Admin")]
    public class ManagerController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ManagerController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new ManagerDashboardViewModel();
            
            // Pending Approvals
            var pendingStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Pending");
            if (pendingStatus != null)
            {
                vm.PendingApprovals = await _context.Transactions
                    .Include(t => t.User)
                    .Include(t => t.TransactionCategory)
                    .Where(t => t.TransactionStatusId == pendingStatus.Id)
                    .OrderByDescending(t => t.Date)
                    .Take(10)
                    .ToListAsync();
                
                vm.TotalApprovalsPending = await _context.Transactions.CountAsync(t => t.TransactionStatusId == pendingStatus.Id);
            }

            // Risk Profiles
            vm.RiskProfiles = await _context.Risks.Take(10).ToListAsync();
            vm.TotalRiskProfiles = await _context.Risks.CountAsync();

            // Projects
            vm.TotalProjects = await _context.Projects.CountAsync();
            vm.ActiveProjects = await _context.Projects.Take(10).ToListAsync();

            // PnL Metrics
            return View(vm);
        }

        public async Task<IActionResult> Trading()
        {
            var vm = new ManagerTradingViewModel();
            var nexoTrades = await _context.NexoTrades.ToListAsync();
            
            var fundingTrades = nexoTrades.Where(t => t.Type == "FUNDING_FEE").ToList();
            vm.TotalFundingCosts = fundingTrades.Sum(t => t.Amount);
            vm.TotalPositiveFunding = fundingTrades.Where(t => t.Amount > 0).Sum(t => t.Amount);
            vm.TotalNegativeFunding = fundingTrades.Where(t => t.Amount < 0).Sum(t => t.Amount);

            vm.TotalRealizedPnL = nexoTrades.Where(t => t.Type == "REALIZED_PNL").Sum(t => t.Amount);
            
            var pnlTrades = nexoTrades.Where(t => t.Type == "REALIZED_PNL").ToList();
            vm.WinningTrades = pnlTrades.Count(t => t.Amount > 0);
            vm.LosingTrades = pnlTrades.Count(t => t.Amount <= 0);
            
            if (pnlTrades.Any())
            {
                vm.WinRate = (decimal)vm.WinningTrades / pnlTrades.Count * 100m;
            }

            vm.RecentTrades = nexoTrades.OrderByDescending(t => t.Timestamp).Take(25).ToList();

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveTransaction(int id)
        {
            var tx = await _context.Transactions.FindAsync(id);
            if (tx == null) return NotFound();

            var completedStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Completed");
            if (completedStatus != null)
            {
                tx.TransactionStatusId = completedStatus.Id;
                await _context.SaveChangesAsync();
                TempData["StatusMessage"] = $"Transaction #{id} approved.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectTransaction(int id)
        {
            var tx = await _context.Transactions.FindAsync(id);
            if (tx == null) return NotFound();

            var failedStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Failed");
            if (failedStatus != null)
            {
                tx.TransactionStatusId = failedStatus.Id;
                
                // If this was a loan request, we'd need to reverse the fiat balance we credited
                // Or if it was a withdrawal, we'd refund the balance. Handled simply here.
                if (tx.Description != null && tx.Description.Contains("Loan Request"))
                {
                    var user = await _context.Users.FindAsync(tx.UserId);
                    if (user != null) {
                        user.AvailableBalance -= tx.Amount ?? 0m;
                    }
                }

                await _context.SaveChangesAsync();
                TempData["StatusMessage"] = $"Transaction #{id} rejected.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadTradesCsv(Microsoft.AspNetCore.Http.IFormFile csvFile)
        {
            if (csvFile == null || csvFile.Length == 0)
            {
                TempData["StatusMessage"] = "Please select a valid CSV file.";
                return RedirectToAction(nameof(Trading));
            }

            try
            {
                using (var stream = csvFile.OpenReadStream())
                {
                    await ProcessCsvStream(stream);
                }
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = "Error parsing CSV: " + ex.Message;
            }

            return RedirectToAction(nameof(Trading));
        }

        private async Task ProcessCsvStream(Stream stream)
        {
            var trades = new List<NexoTrade>();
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
                        continue; // skip header
                    }

                    var parts = line.Split(',');
                    if (parts.Length < 11) continue;

                    var type = parts[3]?.Trim();
                    if (type != "REALIZED_PNL" && type != "FUNDING_FEE") continue;

                    decimal.TryParse(parts[6]?.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal amount);
                    long.TryParse(parts[1]?.Trim(), out long msTimestamp);

                    var trade = new NexoTrade
                    {
                        TransactionId = parts[0]?.Trim(),
                        Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(msTimestamp),
                        Symbol = parts[2]?.Trim(),
                        Type = type,
                        Amount = amount,
                        Asset = parts[8]?.Trim(),
                        Side = parts[9]?.Trim(),
                        DealId = parts[10]?.Trim()
                    };

                    if (!await _context.NexoTrades.AnyAsync(t => t.TransactionId == trade.TransactionId))
                    {
                        trades.Add(trade);
                    }
                }
            }

            if (trades.Any())
            {
                _context.NexoTrades.AddRange(trades);
                await _context.SaveChangesAsync();
            }

            TempData["StatusMessage"] = $"Successfully imported {trades.Count} new performance records!";
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportLocalData()
        {
            try
            {
                var filePath = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "nexo_futures_transactions.csv");
                if (System.IO.File.Exists(filePath))
                {
                    using (var stream = new FileStream(filePath, FileMode.Open))
                    {
                        await ProcessCsvStream(stream);
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = "Error importing local CSV: " + ex.Message;
            }
            return RedirectToAction(nameof(Trading));
        }
    }
}
