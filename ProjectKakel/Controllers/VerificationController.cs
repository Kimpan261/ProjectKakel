using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Models;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class VerificationController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;

        public VerificationController(UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
        {
            _userManager = userManager;
            _env = env;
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
                var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "kyc");
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                var uniqueFileName = Guid.NewGuid().ToString() + "_" + documentUpload.FileName;
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await documentUpload.CopyToAsync(fileStream);
                }

                user.KycDocumentPath = $"/uploads/kyc/{uniqueFileName}";
                user.KycStatus = KycStatus.PendingReview;
                
                await _userManager.UpdateAsync(user);

                TempData["StatusMessage"] = "Document uploaded successfully. Our team will review your submission shortly.";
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
