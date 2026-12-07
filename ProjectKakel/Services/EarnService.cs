using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IEarnService
    {
        Task<ServiceResult> AcceptTermsAsync(ApplicationUser user);
        Task<ServiceResult> DepositAsync(ApplicationUser user, decimal depositAmount);
        Task<ServiceResult> StakeFiatAsync(ApplicationUser user, decimal stakeAmount);
        Task<ServiceResult> StakeEthAsync(ApplicationUser user, decimal stakeEthAmount);
        Task<ServiceResult> ToggleAutoInvestAsync(ApplicationUser user, bool enabled);
    }

    public class EarnService : IEarnService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITransactionLedgerService _ledger;

        public EarnService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ITransactionLedgerService ledger)
        {
            _context = context;
            _userManager = userManager;
            _ledger = ledger;
        }

        public async Task<ServiceResult> AcceptTermsAsync(ApplicationUser user)
        {
            return await ExecuteWithConcurrencyGuardAsync(async () =>
            {
                user.RegulatoryTermsAcceptedAt = DateTime.UtcNow;
                user.AMLPassed = true;
                await _userManager.UpdateAsync(user);

                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = "Regulatory terms accepted. MiCA compliance verified.",
                    Type = "Success"
                });

                await _context.SaveChangesAsync();
                return ServiceResult.Ok("Regulatory compliance confirmed. Professional features fully unlocked.");
            });
        }

        public async Task<ServiceResult> DepositAsync(ApplicationUser user, decimal depositAmount)
        {
            if (depositAmount <= 0)
                return ServiceResult.Fail("Error: Deposit amount must be positive.");

            return await ExecuteWithConcurrencyGuardAsync(async () =>
            {
                user.AvailableBalance += depositAmount;

                await _ledger.AddTransactionAsync(
                    user.Id,
                    depositAmount,
                    TransactionType.Credit,
                    "Cash Deposit",
                    categoryName: "Deposit",
                    statusName: "Completed",
                    impactStatus: "No");

                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = $"Successfully deposited ${depositAmount:N2} to your account.",
                    Type = "Success"
                });

                await _context.SaveChangesAsync();
                return ServiceResult.Ok($"Successfully deposited ${depositAmount:N2}");
            });
        }

        public async Task<ServiceResult> StakeFiatAsync(ApplicationUser user, decimal stakeAmount)
        {
            if (stakeAmount <= 0)
                return ServiceResult.Fail("Error: Staking amount must be positive.");

            if (stakeAmount > user.AvailableBalance)
                return ServiceResult.Fail("Error: Insufficient available balance.");

            return await ExecuteWithConcurrencyGuardAsync(async () =>
            {
                user.AvailableBalance -= stakeAmount;
                user.InvestedBalance += stakeAmount;

                await _ledger.AddTransactionAsync(
                    user.Id,
                    stakeAmount,
                    TransactionType.Debit,
                    "Capital Stake (Internal Move)",
                    categoryName: "Investment",
                    statusName: "Completed",
                    impactStatus: "Yes");

                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = $"Successfully staked ${stakeAmount:N2}. Your capital is now earning rewards.",
                    Type = "Success"
                });

                await _context.SaveChangesAsync();
                return ServiceResult.Ok($"Successfully staked ${stakeAmount:N2}");
            });
        }

        public async Task<ServiceResult> StakeEthAsync(ApplicationUser user, decimal stakeEthAmount)
        {
            if (user.RegulatoryTermsAcceptedAt == null)
                return ServiceResult.Fail("Error: You must accept regulatory terms before staking crypto-assets.");

            if (stakeEthAmount <= 0)
                return ServiceResult.Fail("Error: ETH amount must be positive.");

            if (stakeEthAmount > user.EthereumBalance)
                return ServiceResult.Fail("Error: Insufficient ETH balance.");

            return await ExecuteWithConcurrencyGuardAsync(async () =>
            {
                user.EthereumBalance -= stakeEthAmount;
                user.StakedEthereum += stakeEthAmount;

                await _ledger.AddTransactionAsync(
                    user.Id,
                    stakeEthAmount,
                    TransactionType.Debit,
                    $"Ethereum Staking (ETH {stakeEthAmount:N4})",
                    categoryName: "Investment",
                    statusName: "Completed",
                    impactStatus: "Yes");

                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = $"Successfully staked {stakeEthAmount:N4} ETH. Earning 4.2% APR.",
                    Type = "Success"
                });

                await _context.SaveChangesAsync();
                return ServiceResult.Ok($"Successfully staked {stakeEthAmount:N4} ETH");
            });
        }

        public async Task<ServiceResult> ToggleAutoInvestAsync(ApplicationUser user, bool enabled)
        {
            return await ExecuteWithConcurrencyGuardAsync(async () =>
            {
                user.AutoInvestEnabled = enabled;
                await _userManager.UpdateAsync(user);

                var status = enabled ? "enabled" : "disabled";
                _context.Notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = $"Auto-Invest has been {status}.",
                    Type = "Info"
                });

                await _context.SaveChangesAsync();
                return ServiceResult.Ok($"Auto-Invest {status} successfully.");
            });
        }

        private async Task<ServiceResult> ExecuteWithConcurrencyGuardAsync(Func<Task<ServiceResult>> work)
        {
            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                var result = await work();
                if (tx != null) await tx.CommitAsync();
                return result;
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Error: Concurrent balance update detected. Please refresh and retry.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }
        }
    }
}
