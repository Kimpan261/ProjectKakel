using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Filters;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class SwapController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISwapService _swapService;
        private readonly IPriceOracleService _oracle;

        public SwapController(
            UserManager<ApplicationUser> userManager,
            ISwapService swapService,
            IPriceOracleService oracle)
        {
            _userManager = userManager;
            _swapService = swapService;
            _oracle = oracle;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var model = await _swapService.BuildSwapViewModelAsync(user);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> ExecuteSwap(SwapViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var currentPrice = await _oracle.GetLatestEthPriceUsdAsync();
            model.CurrentFiatBalance = user.AvailableBalance;
            model.CurrentEthBalance = user.EthereumBalance;
            model.CurrentExchangeRate = currentPrice;

            if (!ModelState.IsValid) return View("Index", model);

            var result = model.OrderType == OrderType.Limit
                ? await _swapService.CreateLimitOrderAsync(user, model)
                : await _swapService.ExecuteMarketSwapAsync(user, model, currentPrice);

            if (!result.Succeeded)
            {
                var field = result.Message.Contains("target price", StringComparison.OrdinalIgnoreCase)
                    ? "TargetPrice"
                    : "Amount";
                ModelState.AddModelError(field, result.Message);
                return View("Index", model);
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
