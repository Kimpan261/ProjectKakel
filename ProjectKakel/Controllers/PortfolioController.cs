using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class PortfolioController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPriceOracleService _oracle;

        public PortfolioController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _oracle = oracle;
        }

        public async Task<IActionResult> Index(string period = "1m")
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            // Determine the date cutoff based on the period
            var now = DateTime.UtcNow.Date;
            DateTime? cutoff = period switch
            {
                "7d"  => now.AddDays(-7),
                "1m"  => now.AddMonths(-1),
                "3m"  => now.AddMonths(-3),
                "6m"  => now.AddMonths(-6),
                "1y"  => now.AddYears(-1),
                _     => (DateTime?)null   // "all" — no cutoff
            };

            var query = _context.InvestmentGrowths
                .AsNoTracking()
                .Where(g => g.ApplicationUserId == user.Id);

            if (cutoff.HasValue)
                query = query.Where(g => g.Date >= cutoff.Value);

            var data = await query
                .OrderBy(g => g.Date)
                .ToListAsync();

            if (!data.Any())
            {
                return View(new PortfolioViewModel
                {
                    Period = period,
                    StartBalance = user.InvestedBalance,
                    EndBalance   = user.InvestedBalance
                });
            }

            var startBalance = data.First().InvestedBalance;
            var endBalance   = data.Last().InvestedBalance;
            var gainAbs      = endBalance - startBalance;
            var gainPct      = startBalance != 0
                ? Math.Round(gainAbs / startBalance * 100, 2)
                : 0;

            var vm = new PortfolioViewModel
            {
                Period        = period,
                Labels        = data.Select(g => g.Date.ToString("MMM dd")).ToList(),
                Values        = data.Select(g => g.InvestedBalance).ToList(),
                StartBalance  = startBalance,
                EndBalance    = endBalance,
                GainAbsolute  = gainAbs,
                GainPercent   = gainPct,
                PeakBalance   = data.Max(g => g.InvestedBalance),
                TroughBalance = data.Min(g => g.InvestedBalance),
                DataPoints    = data.Count
            };

            // Calculate Asset Allocation using live ETH price oracle
            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var ethUsd = (user.EthereumBalance + user.StakedEthereum) * ethPrice;
            var totalAssets = user.AvailableBalance + user.InvestedBalance + ethUsd;
            
            vm.TotalEthUsd = ethUsd;

            if (totalAssets > 0)
            {
                vm.CashPercentage = user.AvailableBalance / totalAssets * 100;
                vm.StakedPercentage = user.InvestedBalance / totalAssets * 100;
                vm.EthereumPercentage = ethUsd / totalAssets * 100;
                
                // Visual split: 20% of Staked is considered "Real Estate Projects" for the chart
                vm.ProjectsPercentage = Math.Min(vm.StakedPercentage * 0.2m, 15); 
                vm.StakedPercentage -= vm.ProjectsPercentage;
            }
            else
            {
                vm.CashPercentage = 100;
            }

            return View(vm);
        }
    }
}
