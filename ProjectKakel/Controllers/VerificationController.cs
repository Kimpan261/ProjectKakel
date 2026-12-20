using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class VerificationController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IKycDocumentStorageService _kycStorage;

        public VerificationController(
            UserManager<ApplicationUser> userManager,
            IKycDocumentStorageService kycStorage)
        {
            _userManager = userManager;
            _kycStorage = kycStorage;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(IFormFile? documentUpload)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (documentUpload != null && documentUpload.Length > 0)
            {
                var (succeeded, storageKey, errorMessage) = await _kycStorage.SaveAsync(user.Id, documentUpload);
                if (!succeeded)
                {
                    TempData["ErrorMessage"] = errorMessage;
                    return RedirectToAction(nameof(Index));
                }

                user.KycDocumentPath = storageKey;
                user.KycStatus = KycStatus.PendingReview;

                await _userManager.UpdateAsync(user);

                TempData["StatusMessage"] = "Document encrypted and uploaded securely. Our compliance team will review your submission shortly.";
            }
            else if (user.KycStatus == KycStatus.NotSubmitted && !user.IdentityVerified)
            {
                // Fallback demo mock if no file
                user.KycStatus = KycStatus.PendingReview;
                await _userManager.UpdateAsync(user);
                TempData["StatusMessage"] = "Identity submission simulated! Awaiting admin review.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
