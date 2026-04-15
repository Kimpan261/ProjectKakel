using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class VaultController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IOutboxService _outbox;

        public VaultController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IOutboxService outbox)
        {
            _context = context;
            _userManager = userManager;
            _outbox = outbox;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Stake(decimal amount)
        {
            if (amount <= 0)
            {
                TempData["ErrorMessage"] = "Amount must be greater than zero.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (user.AvailableBalance < amount)
            {
                TempData["ErrorMessage"] = "Insufficient balance.";
                return RedirectToAction(nameof(Index));
            }

            user.AvailableBalance -= amount;
            user.StakedVaultBalance += amount;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                TempData["ErrorMessage"] = "An error occurred while staking.";
                return RedirectToAction(nameof(Index));
            }

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                user.Id,
                $"Successfully staked ${amount:N2} in the Savings Vault.",
                "Success"));

            TempData["StatusMessage"] = $"Successfully staked ${amount:N2}!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unstake(decimal amount)
        {
            if (amount <= 0)
            {
                TempData["ErrorMessage"] = "Amount must be greater than zero.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (user.StakedVaultBalance < amount)
            {
                TempData["ErrorMessage"] = "Insufficient staked balance.";
                return RedirectToAction(nameof(Index));
            }

            user.StakedVaultBalance -= amount;
            user.AvailableBalance += amount;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                TempData["ErrorMessage"] = "An error occurred while unstaking.";
                return RedirectToAction(nameof(Index));
            }

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                user.Id,
                $"Successfully unstaked ${amount:N2} from the Savings Vault.",
                "Success"));

            TempData["StatusMessage"] = $"Successfully unstaked ${amount:N2}!";
            return RedirectToAction(nameof(Index));
        }
    }
}
