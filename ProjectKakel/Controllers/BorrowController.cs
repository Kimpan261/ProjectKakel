using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class BorrowController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFinancialCalculationService _calc;
        private readonly IOutboxService _outbox;
        private readonly IEmailNotificationService _email;
        private readonly IPriceOracleService _oracle;

        public BorrowController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IFinancialCalculationService calc,
            IOutboxService outbox,
            IEmailNotificationService email,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _calc = calc;
            _outbox = outbox;
            _email = email;
            _oracle = oracle;
        }

        // GET /Borrow
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            decimal ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            decimal maxBorrowingCapacity = _calc.CalculateLoanToValue(user.EthereumBalance, ethPrice, 0.75m);
            decimal currentDebt = user.CurrentDebt;

            var viewModel = new BorrowViewModel
            {
                AvailableBalance = user.AvailableBalance,
                CurrentDebt = currentDebt,
                BorrowingCapacity = Math.Max(0, maxBorrowingCapacity - currentDebt),
                EthereumBalance = user.EthereumBalance,
                StatusMessage = TempData["StatusMessage"]?.ToString()
            };

            return View(viewModel);
        }

        // GET /Borrow/MyLoans
        public async Task<IActionResult> MyLoans()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var loans = await _context.LoanRecords
                .Where(l => l.UserId == user.Id)
                .OrderByDescending(l => l.StartDate)
                .ToListAsync();

            return View(loans);
        }

        // POST /Borrow/RequestLoan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestLoan(BorrowViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            decimal ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            decimal maxBorrowingCapacity = _calc.CalculateLoanToValue(user.EthereumBalance, ethPrice, 0.75m);
            decimal availableCapacity = Math.Max(0, maxBorrowingCapacity - user.CurrentDebt);

            if (model.LoanRequestAmount <= 0)
            {
                TempData["StatusMessage"] = "Error: Loan amount must be greater than zero.";
                return RedirectToAction(nameof(Index));
            }
            decimal originationFee = 25m; // Competitive fixed $25 fee
            decimal totalDebt = model.LoanRequestAmount + originationFee;

            if (totalDebt > availableCapacity)
            {
                TempData["StatusMessage"] = "Error: Loan amount plus $25 fee exceeds your borrowing capacity.";
                return RedirectToAction(nameof(Index));
            }
            if (!model.HasAcceptedContract || string.IsNullOrWhiteSpace(model.Signature))
            {
                TempData["StatusMessage"] = "Error: You must accept the terms and provide a signature.";
                return RedirectToAction(nameof(Index));
            }

            ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            
            // Lock the required ETH as collateral (75% LTV)
            var collateralEth = (totalDebt / ethPrice) / 0.75m;
            user.EthereumBalance -= collateralEth;
            user.AvailableBalance += model.LoanRequestAmount;
            user.CurrentDebt += totalDebt;

            var loanRecord = new LoanRecord
            {
                UserId = user.Id,
                Principal = totalDebt,
                OutstandingBalance = totalDebt,
                CollateralEthAmount = collateralEth,
                AnnualInterestRate = 8.5m,
                TermMonths = 12,
                Purpose = model.LoanReason,
                StartDate = DateTime.UtcNow,
                Status = LoanStatus.Active
            };
            _context.LoanRecords.Add(loanRecord);

            var borrowCategory = await _context.TransactionCategories
                .FirstOrDefaultAsync(c => c.CategoryName == "Loan" || c.CategoryName == "Deposit");
            var pendingStatus = await _context.TransactionStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Pending");
            var yesImpact = await _context.AssetImpacts
                .FirstOrDefaultAsync(i => i.ImpactStatus == "Yes");

            _context.Transactions.Add(new Transactions
            {
                UserId = user.Id,
                Amount = model.LoanRequestAmount,
                Date = DateTime.UtcNow,
                Type = TransactionType.Credit,
                Description = $"Crypto-Backed Loan: {model.LoanReason} | Signed: {model.Signature} | Fee: ${originationFee:N2}",
                TransactionCategoryId = borrowCategory?.Id ?? 0,
                TransactionStatusId = pendingStatus?.Id ?? 0,
                IsAssetImpactingId = yesImpact?.Id ?? 0
            });

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                user.Id,
                $"Loan of ${model.LoanRequestAmount:N2} disbursed. {collateralEth:F4} ETH locked as collateral.",
                "Info"));

            await _userManager.UpdateAsync(user);
            await _context.SaveChangesAsync();

            await _email.SendLoanApprovedAsync(user.Email!, model.LoanRequestAmount, collateralEth);
            TempData["StatusMessage"] = $"Success: ${model.LoanRequestAmount:N2} disbursed. {collateralEth:F4} ETH locked.";
            return RedirectToAction(nameof(MyLoans));
        }

        // POST /Borrow/RepayLoan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RepayLoan(int loanId, decimal amount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var loan = await _context.LoanRecords
                .FirstOrDefaultAsync(l => l.Id == loanId && l.UserId == user.Id);

            if (loan == null || loan.Status != LoanStatus.Active)
            {
                TempData["StatusMessage"] = "Error: Loan not found or already closed.";
                return RedirectToAction(nameof(MyLoans));
            }
            if (amount <= 0 || amount > user.AvailableBalance)
            {
                TempData["StatusMessage"] = "Error: Invalid repayment amount.";
                return RedirectToAction(nameof(MyLoans));
            }

            amount = Math.Min(amount, loan.OutstandingBalance);
            user.AvailableBalance -= amount;
            user.CurrentDebt = Math.Max(0, user.CurrentDebt - amount);
            loan.OutstandingBalance -= amount;

            if (loan.OutstandingBalance <= 0)
            {
                loan.Status = LoanStatus.PaidOff;
                loan.PaidOffDate = DateTime.UtcNow;
                loan.OutstandingBalance = 0;
                user.EthereumBalance += loan.CollateralEthAmount;

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Loan #{loan.Id} fully repaid! {loan.CollateralEthAmount:F4} ETH collateral released.",
                    "Success"));
            }
            else
            {
                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Repayment of ${amount:N2} applied. Outstanding: ${loan.OutstandingBalance:N2}.",
                    "Info"));
            }

            await _userManager.UpdateAsync(user);
            await _context.SaveChangesAsync();

            await _email.SendLoanRepaidAsync(user.Email!, amount, loan.Status == LoanStatus.PaidOff, loan.OutstandingBalance);
            TempData["StatusMessage"] = loan.Status == LoanStatus.PaidOff
                ? $"Success: Loan fully repaid! {loan.CollateralEthAmount:F4} ETH unlocked."
                : $"Success: ${amount:N2} repaid. ${loan.OutstandingBalance:N2} remaining.";

            return RedirectToAction(nameof(MyLoans));
        }
    }
}
