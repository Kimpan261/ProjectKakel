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

        // Liquidation Threshold: 90% (If debt >= 90% of collateral value, liquidate)
        private const decimal LiquidationThreshold = 0.90m;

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
            var activeLoans = await _context.LoanRecords
                .Include(l => l.User)
                .Where(l => l.Status == LoanStatus.Active && l.CollateralEthAmount > 0)
                .ToListAsync();

            int liquidationsCount = 0;

            foreach (var loan in activeLoans)
            {
                var user = loan.User;
                if (user == null) continue;

                decimal collateralValue = loan.CollateralEthAmount * ethPrice;
                decimal healthFactor = collateralValue > 0 ? loan.OutstandingBalance / collateralValue : decimal.MaxValue;

                if (healthFactor >= LiquidationThreshold)
                {
                    _logger.LogWarning("LIQUIDATION TRIGGERED: User {Email}, Loan #{Id}, Debt: ${Debt}, Collateral: ${CollValue}, HF: {HF}", 
                        user.Email, loan.Id, loan.OutstandingBalance, collateralValue, healthFactor);

                    // 1. Mark loan as Defaulted
                    loan.Status = LoanStatus.Defaulted;

                    // 2. Wipe the specific debt from the user's global debt tracker
                    decimal debtToWipe = loan.OutstandingBalance;
                    user.CurrentDebt = Math.Max(0, user.CurrentDebt - debtToWipe);
                    
                    // The collateral (loan.CollateralEthAmount) is kept by the protocol. It is NOT returned to user.EthereumBalance.
                    decimal seizedEth = loan.CollateralEthAmount;

                    await _userManager.UpdateAsync(user);

                    // 3. Notify user
                    await _email.SendGeneralNotificationAsync(user.Email!, "URGENT: Your Loan has been Liquidated", 
                        $"Due to market volatility (ETH Price: ${ethPrice:N2}), your collateral value dropped below the safety threshold. " +
                        $"Your loan #{loan.Id} of ${debtToWipe:N2} has been settled by seizing {seizedEth:N4} ETH.");

                    liquidationsCount++;
                }
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation("Liquidation Check finished. Checked {Count} loans, {LiqCount} liquidations in {Elapsed}ms", 
                activeLoans.Count, liquidationsCount, sw.ElapsedMilliseconds);
        }
    }
}
