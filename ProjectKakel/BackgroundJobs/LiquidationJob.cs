using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Diagnostics;

namespace ProjectKakel.BackgroundJobs
{
    public class LiquidationJob
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPriceOracleService _oracle;
        private readonly IEmailNotificationService _email;
        private readonly ILogger<LiquidationJob> _logger;

        // Liquidation Threshold: 80% (If debt > 80% of collateral value, liquidate)
        private const decimal LiquidationThreshold = 0.80m;

        public LiquidationJob(ApplicationDbContext context, UserManager<ApplicationUser> userManager, 
            IPriceOracleService oracle, IEmailNotificationService email, ILogger<LiquidationJob> logger)
        {
            _context = context;
            _userManager = userManager;
            _oracle = oracle;
            _email = email;
            _logger = logger;
        }

        public async Task ProcessAsync()
        {
            var sw = Stopwatch.StartNew();
            _logger.LogInformation("Liquidation Check started at {Time}", DateTime.UtcNow);

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var usersWithDebt = await _userManager.Users
                .Where(u => u.CurrentDebt > 0 && u.EthereumBalance > 0)
                .ToListAsync();

            int liquidationsCount = 0;

            foreach (var user in usersWithDebt)
            {
                decimal collateralValue = user.EthereumBalance * ethPrice;
                decimal healthFactor = collateralValue > 0 ? user.CurrentDebt / collateralValue : decimal.MaxValue;

                if (healthFactor >= LiquidationThreshold)
                {
                    _logger.LogWarning("LIQUIDATION TRIGGERED: User {Email}, Debt: ${Debt}, Collateral: ${CollValue}, HF: {HF}", 
                        user.Email, user.CurrentDebt, collateralValue, healthFactor);

                    // 1. Wipe debt
                    decimal debtToWipe = user.CurrentDebt;
                    user.CurrentDebt = 0;

                    // 2. Seize collateral (In a real app, this would be sold or moved to a treasury)
                    decimal seizedEth = user.EthereumBalance;
                    user.EthereumBalance = 0;

                    await _userManager.UpdateAsync(user);

                    // 3. Notify user
                    await _email.SendGeneralNotificationAsync(user.Email!, "URGENT: Your Position has been Liquidated", 
                        $"Due to market volatility (ETH Price: ${ethPrice:N2}), your collateral value dropped below the safety threshold. " +
                        $"Your loan of ${debtToWipe:N2} has been settled by seizing {seizedEth:N4} ETH.");

                    liquidationsCount++;
                }
            }

            _logger.LogInformation("Liquidation Check finished. Processed {Count} users, {LiqCount} liquidations in {Elapsed}ms", 
                usersWithDebt.Count, liquidationsCount, sw.ElapsedMilliseconds);
        }
    }
}
