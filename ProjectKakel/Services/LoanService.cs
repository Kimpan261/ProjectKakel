using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface ILoanService
    {
        Task<List<LoanRecord>> GetUserLoansAsync(string userId);
        Task<BorrowViewModel> BuildBorrowViewModelAsync(ApplicationUser user, string? statusMessage);
        Task<ServiceResult> RequestLoanAsync(ApplicationUser user, BorrowViewModel model);
        Task<ServiceResult> RepayLoanAsync(ApplicationUser user, int loanId, decimal amount);
    }

    public class LoanService : ILoanService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFinancialCalculationService _calc;
        private readonly ITransactionLedgerService _ledger;
        private readonly IOutboxService _outbox;
        private readonly IPriceOracleService _oracle;

        public LoanService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IFinancialCalculationService calc,
            ITransactionLedgerService ledger,
            IOutboxService outbox,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _calc = calc;
            _ledger = ledger;
            _outbox = outbox;
            _oracle = oracle;
        }

        public async Task<List<LoanRecord>> GetUserLoansAsync(string userId)
        {
            return await _context.LoanRecords
                .AsNoTracking()
                .Where(l => l.UserId == userId)
                .OrderByDescending(l => l.StartDate)
                .ToListAsync();
        }

        public async Task<BorrowViewModel> BuildBorrowViewModelAsync(ApplicationUser user, string? statusMessage)
        {
            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var maxBorrowingCapacity = _calc.CalculateLoanToValue(user.EthereumBalance, ethPrice);

            return new BorrowViewModel
            {
                AvailableBalance = user.AvailableBalance,
                CurrentDebt = user.CurrentDebt,
                BorrowingCapacity = Math.Max(0, maxBorrowingCapacity - user.CurrentDebt),
                EthereumBalance = user.EthereumBalance,
                StatusMessage = statusMessage
            };
        }

        public async Task<ServiceResult> RequestLoanAsync(ApplicationUser user, BorrowViewModel model)
        {
            if (model.LoanRequestAmount <= 0)
                return ServiceResult.Fail("Error: Loan amount must be greater than zero.");

            if (!model.HasAcceptedContract || string.IsNullOrWhiteSpace(model.Signature))
                return ServiceResult.Fail("Error: You must accept the terms and provide a signature.");

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var maxBorrowingCapacity = _calc.CalculateLoanToValue(user.EthereumBalance, ethPrice);
            var availableCapacity = Math.Max(0, maxBorrowingCapacity - user.CurrentDebt);

            if (model.LoanRequestAmount > availableCapacity)
                return ServiceResult.Fail("Error: Loan amount exceeds your borrowing capacity.");

            var collateralEth = (model.LoanRequestAmount / ethPrice) * 2m;

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.EthereumBalance -= collateralEth;
                user.AvailableBalance += model.LoanRequestAmount;
                user.CurrentDebt += model.LoanRequestAmount;

                _context.LoanRecords.Add(new LoanRecord
                {
                    UserId = user.Id,
                    Principal = model.LoanRequestAmount,
                    OutstandingBalance = model.LoanRequestAmount,
                    CollateralEthAmount = collateralEth,
                    AnnualInterestRate = 8.5m,
                    TermMonths = 12,
                    Purpose = model.LoanReason,
                    StartDate = DateTime.UtcNow,
                    Status = LoanStatus.Active
                });

                await _ledger.AddTransactionAsync(
                    user.Id,
                    model.LoanRequestAmount,
                    TransactionType.Credit,
                    $"Crypto-Backed Loan: {model.LoanReason} | Signed: {model.Signature}",
                    categoryName: "Loan",
                    statusName: "Pending",
                    impactStatus: "Yes",
                    fallbackCategoryName: "Deposit");

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Loan of ${model.LoanRequestAmount:N2} disbursed. {collateralEth:F4} ETH locked as collateral.",
                    "Info"));

                if (!string.IsNullOrEmpty(user.Email))
                {
                    await _outbox.PublishAsync("Email:LoanApproved", new LoanApprovedEmailPayload(
                        user.Email, model.LoanRequestAmount, collateralEth));
                }

                await _userManager.UpdateAsync(user);
                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Error: Your balance was modified concurrently. Please refresh and try again.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }

            return ServiceResult.Ok($"Success: ${model.LoanRequestAmount:N2} disbursed. {collateralEth:F4} ETH locked.");
        }

        public async Task<ServiceResult> RepayLoanAsync(ApplicationUser user, int loanId, decimal amount)
        {
            var loan = await _context.LoanRecords
                .FirstOrDefaultAsync(l => l.Id == loanId && l.UserId == user.Id);

            if (loan == null || loan.Status != LoanStatus.Active)
                return ServiceResult.Fail("Error: Loan not found or already closed.");

            if (amount <= 0 || amount > user.AvailableBalance)
                return ServiceResult.Fail("Error: Invalid repayment amount.");

            amount = Math.Min(amount, loan.OutstandingBalance);

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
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

                if (!string.IsNullOrEmpty(user.Email))
                {
                    await _outbox.PublishAsync("Email:LoanRepaid", new LoanRepaidEmailPayload(
                        user.Email, amount, loan.Status == LoanStatus.PaidOff, loan.OutstandingBalance));
                }

                await _userManager.UpdateAsync(user);
                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Error: Your balance was modified concurrently. Please refresh and try again.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }

            return ServiceResult.Ok(loan.Status == LoanStatus.PaidOff
                ? $"Success: Loan fully repaid! {loan.CollateralEthAmount:F4} ETH unlocked."
                : $"Success: ${amount:N2} repaid. ${loan.OutstandingBalance:N2} remaining.");
        }
    }
}
