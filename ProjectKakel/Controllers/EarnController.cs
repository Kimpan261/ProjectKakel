using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Filters;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class EarnController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEarnService _earnService;

        public EarnController(UserManager<ApplicationUser> userManager, IEarnService earnService)
        {
            _userManager = userManager;
            _earnService = earnService;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var viewModel = new EarnViewModel
            {
                AvailableBalance = user.AvailableBalance,
                InvestedBalance = user.InvestedBalance,
                EthereumBalance = user.EthereumBalance,
                StakedEthereum = user.StakedEthereum,
                AutoInvestEnabled = user.AutoInvestEnabled,
                AMLPassed = user.AMLPassed,
                NeedsRegulatoryAcceptance = user.RegulatoryTermsAcceptedAt == null,
                StatusMessage = TempData["StatusMessage"]?.ToString()
            };

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptTerms()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _earnService.AcceptTermsAsync(user);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> StakeEth(decimal stakeEthAmount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _earnService.StakeEthAsync(user, stakeEthAmount);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> Deposit(decimal depositAmount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _earnService.DepositAsync(user, depositAmount);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> Stake(decimal stakeAmount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _earnService.StakeFiatAsync(user, stakeAmount);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAutoInvest(bool enabled)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _earnService.ToggleAutoInvestAsync(user, enabled);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
