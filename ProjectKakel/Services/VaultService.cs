using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IVaultService
    {
        Task<ServiceResult> StakeAsync(ApplicationUser user, decimal amount);
        Task<ServiceResult> UnstakeAsync(ApplicationUser user, decimal amount);
    }

    public class VaultService : IVaultService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IOutboxService _outbox;

        public VaultService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IOutboxService outbox)
        {
            _context = context;
            _userManager = userManager;
            _outbox = outbox;
        }

        public async Task<ServiceResult> StakeAsync(ApplicationUser user, decimal amount)
        {
            if (amount <= 0)
                return ServiceResult.Fail("Amount must be greater than zero.");

            if (user.AvailableBalance < amount)
                return ServiceResult.Fail("Insufficient balance.");

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.AvailableBalance -= amount;
                user.StakedVaultBalance += amount;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    if (tx != null) await tx.RollbackAsync();
                    return ServiceResult.Fail("An error occurred while staking.");
                }

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Successfully staked ${amount:N2} in the Savings Vault.",
                    "Success"));

                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();

                return ServiceResult.Ok($"Successfully staked ${amount:N2}!");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Concurrent balance update detected. Please refresh and try again.");
            }
        }

        public async Task<ServiceResult> UnstakeAsync(ApplicationUser user, decimal amount)
        {
            if (amount <= 0)
                return ServiceResult.Fail("Amount must be greater than zero.");

            if (user.StakedVaultBalance < amount)
                return ServiceResult.Fail("Insufficient staked balance.");

            await using var tx = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.StakedVaultBalance -= amount;
                user.AvailableBalance += amount;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    if (tx != null) await tx.RollbackAsync();
                    return ServiceResult.Fail("An error occurred while unstaking.");
                }

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Successfully unstaked ${amount:N2} from the Savings Vault.",
                    "Success"));

                await _context.SaveChangesAsync();
                if (tx != null) await tx.CommitAsync();

                return ServiceResult.Ok($"Successfully unstaked ${amount:N2}!");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Concurrent balance update detected. Please refresh and try again.");
            }
        }
    }
}
