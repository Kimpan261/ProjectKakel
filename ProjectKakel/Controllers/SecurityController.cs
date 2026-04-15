using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class SecurityController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITwoFactorService _twoFactorService;
        private readonly ProjectKakel.Data.ApplicationDbContext _context;

        public SecurityController(UserManager<ApplicationUser> userManager, 
            ITwoFactorService twoFactorService,
            ProjectKakel.Data.ApplicationDbContext context)
        {
            _userManager = userManager;
            _twoFactorService = twoFactorService;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            return View(user);
        }

        [HttpGet]
        public async Task<IActionResult> EnableTwoFactor()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var qrCodeUri = await _twoFactorService.GenerateQrCodeUriAsync(user);
            var sharedKey = await _twoFactorService.GetAuthenticatorKeyAsync(user);

            ViewBag.QrCodeUri = qrCodeUri;
            ViewBag.SharedKey = sharedKey;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnableTwoFactor(string code)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var isVerified = await _twoFactorService.VerifyCodeAsync(user, code);
            if (!isVerified)
            {
                ModelState.AddModelError("code", "Invalid verification code.");
                var qrCodeUri = await _twoFactorService.GenerateQrCodeUriAsync(user);
                var sharedKey = await _twoFactorService.GetAuthenticatorKeyAsync(user);
                ViewBag.QrCodeUri = qrCodeUri;
                ViewBag.SharedKey = sharedKey;
                return View();
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            TempData["StatusMessage"] = "Two-factor authentication has been enabled.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisableTwoFactor()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);
            TempData["StatusMessage"] = "Two-factor authentication has been disabled.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> AuditTrail()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var logs = await _context.AuditLogs
                .Where(a => a.UserId == user.Id)
                .OrderByDescending(a => a.Timestamp)
                .Take(50)
                .ToListAsync();

            return View(logs);
        }
    }
}
