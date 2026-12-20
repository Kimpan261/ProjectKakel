using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IWithdrawalService
    {
        Task<ServiceResult> RequestFiatWithdrawalAsync(ApplicationUser user, decimal amount, string destinationAccount);
        Task<ServiceResult> WithdrawEthCollateralAsync(ApplicationUser user, decimal ethAmount, string destinationWalletAddress);
    }

    public class WithdrawalService : IWithdrawalService
    {
        private static readonly Regex EthAddressRegex = new("^0x[0-9a-fA-F]{40}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITransactionLedgerService _ledger;
        private readonly IOutboxService _outbox;
        private readonly IPriceOracleService _oracle;
        private readonly IFinancialCalculationService _calc;
        private readonly IPayoutProviderService _payoutProvider;

        public WithdrawalService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ITransactionLedgerService ledger,
            IOutboxService outbox,
            IPriceOracleService oracle,
            IFinancialCalculationService calc,
            IPayoutProviderService payoutProvider)
        {
            _context = context;
            _userManager = userManager;
            _ledger = ledger;
            _outbox = outbox;
            _oracle = oracle;
            _calc = calc;
            _payoutProvider = payoutProvider;
        }

        public async Task<ServiceResult> RequestFiatWithdrawalAsync(
            ApplicationUser user, decimal amount, string destinationAccount)
        {
            if (!user.IdentityVerified)
                return ServiceResult.Fail("KYC identity verification is required before requesting withdrawals.");

            if (amount < 10m || amount > 50000m)
                return ServiceResult.Fail("Withdrawal amount must be between $10 and $50,000.");

            if (string.IsNullOrWhiteSpace(destinationAccount) || destinationAccount.Trim().Length < 4)
                return ServiceResult.Fail("Please enter a valid bank account or IBAN destination.");

            if (amount > user.AvailableBalance)
                return ServiceResult.Fail("Insufficient available fiat balance.");

            var destination = destinationAccount.Trim();

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                // Escrow immediately so user cannot double-spend while awaiting Manager/Admin approval
                user.AvailableBalance -= amount;
                await _userManager.UpdateAsync(user);

                await _ledger.AddTransactionAsync(
                    user.Id,
                    amount,
                    TransactionType.Debit,
                    $"Fiat Withdrawal Request: ${amount:N2} → {destination}",
                    categoryName: "Withdrawal",
                    statusName: "Pending",
                    impactStatus: "Yes",
                    fallbackCategoryName: "Deposit");

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Withdrawal request for ${amount:N2} to {destination} submitted for approval.",
                    "Info"));

                if (!string.IsNullOrEmpty(user.Email))
                {
                    await _outbox.PublishAsync("Email:WithdrawalRequested", new WithdrawalRequestedEmailPayload(
                        user.Email, amount, destination));
                }

                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();

                return ServiceResult.Ok($"Withdrawal request of ${amount:N2} submitted for approval.");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Concurrent balance update detected. Please refresh and retry.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }
        }

        public async Task<ServiceResult> WithdrawEthCollateralAsync(
            ApplicationUser user, decimal ethAmount, string destinationWalletAddress)
        {
            if (!user.IdentityVerified)
                return ServiceResult.Fail("KYC identity verification is required before withdrawing ETH collateral.");

            if (ethAmount < 0.001m || ethAmount > 1000m)
                return ServiceResult.Fail("ETH withdrawal amount must be between 0.001 and 1,000 ETH.");

            var destination = (destinationWalletAddress ?? string.Empty).Trim();
            if (!EthAddressRegex.IsMatch(destination))
                return ServiceResult.Fail("Please enter a valid Ethereum wallet address (0x followed by 40 hex characters).");

            if (ethAmount > user.EthereumBalance)
                return ServiceResult.Fail("Insufficient unlocked ETH balance.");

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var remainingEth = user.EthereumBalance - ethAmount;

            // Collateral safety check: if user has active debt, remaining ETH must still cover borrowing capacity
            if (user.CurrentDebt > 0m)
            {
                var remainingCapacity = _calc.CalculateLoanToValue(remainingEth, ethPrice);
                if (remainingCapacity < user.CurrentDebt)
                {
                    return ServiceResult.Fail($"Cannot withdraw {ethAmount:F4} ETH — it is needed to secure your active debt of ${user.CurrentDebt:N2}.");
                }
            }

            var usdValue = Math.Round(ethAmount * ethPrice, 2);

            var payout = await _payoutProvider.BroadcastEthWithdrawalAsync(user.Id, ethAmount, destination);
            if (!payout.Succeeded)
            {
                return ServiceResult.Fail(payout.Message);
            }

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.EthereumBalance = remainingEth;
                user.EthereumCostBasisUsd = Math.Max(0m, user.EthereumCostBasisUsd - usdValue);
                await _userManager.UpdateAsync(user);

                await _ledger.AddTransactionAsync(
                    user.Id,
                    usdValue,
                    TransactionType.Debit,
                    $"ETH Collateral Withdrawal [{payout.Mode}]: -{ethAmount:F4} ETH (${usdValue:N2}) → {destination} | Tx: {payout.ReferenceId}",
                    categoryName: "Withdrawal",
                    statusName: "Completed",
                    impactStatus: "Yes",
                    fallbackCategoryName: "Investment");

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Withdrew {ethAmount:F4} ETH (${usdValue:N2}) to {destination} [{payout.Mode}] (Tx: {payout.ReferenceId}).",
                    "Success"));

                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();

                return ServiceResult.Ok($"Successfully withdrew {ethAmount:F4} ETH (${usdValue:N2}) to {destination} ({payout.Mode}, Tx: {payout.ReferenceId}).");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Concurrent balance update detected. Please refresh and retry.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }
        }
    }
}
