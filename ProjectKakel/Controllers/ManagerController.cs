using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize(Roles = "Manager,Admin")]
    public class ManagerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly INexoTradeService _nexoTradeService;
        private readonly IPayoutProviderService _payoutProvider;
        private readonly IOutboxService _outbox;

        public ManagerController(
            ApplicationDbContext context,
            INexoTradeService nexoTradeService,
            IPayoutProviderService payoutProvider,
            IOutboxService outbox)
        {
            _context = context;
            _nexoTradeService = nexoTradeService;
            _payoutProvider = payoutProvider;
            _outbox = outbox;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new ManagerDashboardViewModel();

            var pendingStatus = await _context.TransactionStatuses
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.StatusName == "Pending");

            if (pendingStatus != null)
            {
                vm.PendingApprovals = await _context.Transactions
                    .AsNoTracking()
                    .Include(t => t.User)
                    .Include(t => t.TransactionCategory)
                    .Where(t => t.TransactionStatusId == pendingStatus.Id)
                    .OrderByDescending(t => t.Date)
                    .Take(10)
                    .ToListAsync();

                vm.TotalApprovalsPending = await _context.Transactions
                    .AsNoTracking()
                    .CountAsync(t => t.TransactionStatusId == pendingStatus.Id);
            }

            vm.RiskProfiles = await _context.Risks.AsNoTracking().Take(10).ToListAsync();
            vm.TotalRiskProfiles = await _context.Risks.AsNoTracking().CountAsync();

            vm.TotalProjects = await _context.Projects.AsNoTracking().CountAsync();
            vm.ActiveProjects = await _context.Projects.AsNoTracking().Take(10).ToListAsync();

            return View(vm);
        }

        public async Task<IActionResult> Trading()
        {
            var vm = await _nexoTradeService.GetTradingDashboardAsync();
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveTransaction(int id)
        {
            var tx = await _context.Transactions.FindAsync(id);
            if (tx == null) return NotFound();

            var completedStatus = await _context.TransactionStatuses
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.StatusName == "Completed");

            if (completedStatus != null)
            {
                if (tx.Description != null && tx.Description.Contains("Fiat Withdrawal Request"))
                {
                    var user = await _context.Users.FindAsync(tx.UserId);
                    var amount = tx.Amount ?? 0m;
                    var destIdx = tx.Description.IndexOf('→');
                    var destination = destIdx >= 0 ? tx.Description[(destIdx + 1)..].Trim() : "Bank Account";

                    var payout = await _payoutProvider.ExecuteFiatPayoutAsync(id, amount, destination, user?.Email);
                    if (!payout.Succeeded)
                    {
                        TempData["ErrorMessage"] = $"Approval aborted — {payout.Message}";
                        return RedirectToAction(nameof(Index));
                    }

                    tx.Description = $"{tx.Description} | Payout Ref: {payout.ReferenceId} ({payout.Mode})";
                    if (user != null)
                    {
                        await _outbox.PublishAsync("Notification", new NotificationPayload(
                            user.Id,
                            $"Withdrawal #{id} (${amount:N2}) approved & dispatched ({payout.Mode}, Ref: {payout.ReferenceId}).",
                            "Success"));

                        if (!string.IsNullOrEmpty(user.Email))
                        {
                            await _outbox.PublishAsync("Email:WithdrawalApproved", new WithdrawalApprovedEmailPayload(
                                user.Email, amount, payout.ReferenceId, payout.Mode));
                        }
                    }

                    TempData["StatusMessage"] = $"Withdrawal #{id} approved & dispatched ({payout.Mode}, Ref: {payout.ReferenceId}).";
                }
                else
                {
                    TempData["StatusMessage"] = $"Transaction #{id} approved.";
                }

                tx.TransactionStatusId = completedStatus.Id;
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectTransaction(int id)
        {
            var tx = await _context.Transactions.FindAsync(id);
            if (tx == null) return NotFound();

            var failedStatus = await _context.TransactionStatuses
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.StatusName == "Failed");

            if (failedStatus != null)
            {
                tx.TransactionStatusId = failedStatus.Id;

                if (tx.Description != null && tx.Description.Contains("Loan Request"))
                {
                    var user = await _context.Users.FindAsync(tx.UserId);
                    if (user != null)
                    {
                        user.AvailableBalance -= tx.Amount ?? 0m;
                    }
                }
                else if (tx.Description != null && tx.Description.Contains("Fiat Withdrawal Request"))
                {
                    var user = await _context.Users.FindAsync(tx.UserId);
                    if (user != null)
                    {
                        user.AvailableBalance += tx.Amount ?? 0m;
                        _context.Notifications.Add(new Notification
                        {
                            UserId = user.Id,
                            Message = $"Withdrawal request #{id} (${tx.Amount ?? 0m:N2}) was rejected and refunded to your Available Balance.",
                            Type = "Warning"
                        });
                    }
                }

                await _context.SaveChangesAsync();
                TempData["StatusMessage"] = $"Transaction #{id} rejected.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadTradesCsv(IFormFile csvFile)
        {
            if (csvFile == null || csvFile.Length == 0)
            {
                TempData["StatusMessage"] = "Please select a valid CSV file.";
                return RedirectToAction(nameof(Trading));
            }

            try
            {
                using var stream = csvFile.OpenReadStream();
                var imported = await _nexoTradeService.ImportCsvStreamAsync(stream);
                TempData["StatusMessage"] = $"Successfully imported {imported} new performance records!";
            }
            catch (Exception ex)
            {
                TempData["StatusMessage"] = "Error parsing CSV: " + ex.Message;
            }

            return RedirectToAction(nameof(Trading));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportLocalData()
        {
            try
            {
                var filePath = Path.Combine(Directory.GetCurrentDirectory(), "nexo_futures_transactions.csv");
                if (System.IO.File.Exists(filePath))
                {
                    using var stream = new FileStream(filePath, FileMode.Open);
                    var imported = await _nexoTradeService.ImportCsvStreamAsync(stream);
                    TempData["StatusMessage"] = $"Successfully imported {imported} new performance records!";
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
