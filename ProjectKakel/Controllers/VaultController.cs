using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Filters;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class VaultController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IVaultService _vaultService;

        public VaultController(UserManager<ApplicationUser> userManager, IVaultService vaultService)
        {
            _userManager = userManager;
            _vaultService = vaultService;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> Stake(decimal amount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var result = await _vaultService.StakeAsync(user, amount);
            TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> Unstake(decimal amount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var result = await _vaultService.UnstakeAsync(user, amount);
            TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
