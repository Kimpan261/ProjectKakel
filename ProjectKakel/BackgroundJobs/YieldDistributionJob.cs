using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Diagnostics;

namespace ProjectKakel.BackgroundJobs
{
    public class YieldDistributionJob
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<YieldDistributionJob> _logger;

        // Annual Percentage Yield (APY): 5%
        private const decimal DailyApyRate = 0.05m / 365.25m;

        public YieldDistributionJob(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ILogger<YieldDistributionJob> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task ProcessAsync()
        {
            var sw = Stopwatch.StartNew();
            _logger.LogInformation("Yield Distribution started at {Time}", DateTime.UtcNow);

            var usersInVault = await _userManager.Users
                .Where(u => u.StakedVaultBalance > 0)
                .ToListAsync();

            int processedCount = 0;
            decimal totalYieldDistributed = 0;

            foreach (var user in usersInVault)
            {
                decimal yield = user.StakedVaultBalance * DailyApyRate;
                
                if (yield > 0.0001m) // Prevent tiny dust updates
                {
                    user.StakingYieldEarned += yield;

                    if (user.IsDripEnabled)
                    {
                        // Compounding: Add back to vault
                        user.StakedVaultBalance += yield;
                    }
                    else
                    {
                        // Payout: Add to available cash
                        user.AvailableBalance += yield;
                    }
                    
                    // ── Analytics Enhancement: Record Yield History ──
                    _context.YieldHistories.Add(new YieldHistory
                    {
                        UserId = user.Id,
                        YieldAmount = yield,
                        NewBalance = user.StakedVaultBalance,
                        Timestamp = DateTime.UtcNow
                    });

                    await _userManager.UpdateAsync(user);
                    
                    totalYieldDistributed += yield;
                    processedCount++;
                }
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Yield Distribution finished. Processed {Count} users, Distributed ${Total:N4} in {Elapsed}ms", 
                processedCount, totalYieldDistributed, sw.ElapsedMilliseconds);
        }
    }
}
