using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Filters;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize(Policy = "RequireAdmin")]
    public class AdminController : Controller
    {
        private readonly IAdminUserService _adminUserService;
        private readonly IKycReviewService _kycReviewService;
        private readonly ILiquidationService _liquidationService;

        public AdminController(
            IAdminUserService adminUserService,
            IKycReviewService kycReviewService,
            ILiquidationService liquidationService)
        {
            _adminUserService = adminUserService;
            _kycReviewService = kycReviewService;
            _liquidationService = liquidationService;
        }

        private string CurrentAdminId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "System";
        private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

        public async Task<IActionResult> Index()
        {
            var model = await _adminUserService.GetDashboardStatsAsync();
            return View(model);
        }

        // ── User Management ───────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> Users(string? searchQuery)
        {
            var users = await _adminUserService.SearchUsersAsync(searchQuery);
            ViewData["SearchQuery"] = searchQuery;
            return View(users);
        }

        [HttpGet]
        public async Task<IActionResult> UserDetails(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var (user, roles) = await _adminUserService.GetUserDetailsAsync(id);
            if (user == null) return NotFound();

            ViewData["Roles"] = roles;
            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUserBalances(string id, decimal availableBalance, decimal investedBalance, decimal currentDebt, decimal ethereumBalance, decimal stakedEthereum)
        {
            var result = await _adminUserService.UpdateUserBalancesAsync(
                id, availableBalance, investedBalance, currentDebt, ethereumBalance, stakedEthereum, CurrentAdminId, ClientIp);

            if (!result.Succeeded && result.Message == "User not found.") return NotFound();

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(UserDetails), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserLockout(string id)
        {
            var result = await _adminUserService.ToggleUserLockoutAsync(id, CurrentAdminId, ClientIp);
            if (!result.Succeeded) return NotFound();

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(UserDetails), new { id });
        }

        // ── Compliance & KYC ──────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> ComplianceQueue(string? searchQuery)
        {
            var users = await _kycReviewService.GetComplianceQueueAsync(searchQuery);
            ViewData["SearchQuery"] = searchQuery;
            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveCompliance(string id, string type)
        {
            var result = await _kycReviewService.ApproveComplianceAsync(id, type, CurrentAdminId, ClientIp);
            if (!result.Succeeded && result.Message == "User not found.") return NotFound();

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(ComplianceQueue));
        }

        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> KycQueue()
        {
            var pending = await _kycReviewService.GetPendingKycQueueAsync();
            return View(pending);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadKycDocument(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return NotFound();

            var doc = await _kycReviewService.GetKycDocumentForAdminAsync(userId, CurrentAdminId, ClientIp);
            if (doc == null) return NotFound();

            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(doc.Content, doc.ContentType, doc.DownloadFileName);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> ApproveKyc(string userId)
        {
            var result = await _kycReviewService.ApproveKycAsync(userId);
            if (!result.Succeeded) return NotFound();

            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(KycQueue));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> RejectKyc(string userId, string reason)
        {
            var result = await _kycReviewService.RejectKycAsync(userId, reason);
            if (!result.Succeeded) return NotFound();

            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(KycQueue));
        }

        // ── Notifications & Settings & Audit Logs ─────────────────────────────

        [HttpGet]
        public IActionResult BroadcastMessage() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BroadcastMessage(string message, string? type, string targetGroup)
        {
            var result = await _adminUserService.BroadcastMessageAsync(message, type, targetGroup, CurrentAdminId, ClientIp);
            if (!result.Succeeded)
            {
                ModelState.AddModelError("", result.Message);
                return View();
            }

            TempData["SuccessMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Settings()
        {
            var settings = await _adminUserService.GetOrSeedSettingsAsync();
            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSettings(IFormCollection form)
        {
            var updates = new Dictionary<int, string>();
            foreach (var key in form.Keys)
            {
                if (key.StartsWith("setting_", StringComparison.Ordinal) &&
                    int.TryParse(key.AsSpan("setting_".Length), out var settingId))
                {
                    updates[settingId] = form[key].ToString();
                }
            }

            var (hasChanges, message) = await _adminUserService.SaveSettingsAsync(updates, CurrentAdminId, ClientIp);
            TempData[hasChanges ? "SuccessMessage" : "InfoMessage"] = message;
            return RedirectToAction(nameof(Settings));
        }

        [HttpGet]
        public async Task<IActionResult> AuditLogs(string? searchStr, int page = 1)
        {
            var (logs, totalPages) = await _adminUserService.GetAuditLogsAsync(searchStr, page);
            ViewData["SearchStr"] = searchStr;
            ViewData["CurrentPage"] = page;
            ViewData["TotalPages"] = totalPages;
            return View(logs);
        }

        // ── Liquidations ──────────────────────────────────────────────────────

        [HttpGet]
        public async Task<IActionResult> LiquidationMonitor()
        {
            var (monitorList, ethPrice) = await _liquidationService.GetLiquidationMonitorAsync();
            ViewBag.EthPrice = ethPrice;
            return View(monitorList);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TriggerLiquidation(string userId)
        {
            var adminEmail = User.FindFirstValue(ClaimTypes.Email);
            var result = await _liquidationService.TriggerLiquidationAsync(userId, CurrentAdminId, adminEmail, ClientIp);
            if (!result.Succeeded && result.Message == "User not found.") return NotFound();

            TempData[result.TempDataKey] = result.Message;
            return RedirectToAction(nameof(LiquidationMonitor));
        }

        [HttpGet]
        public async Task<IActionResult> LiquidationApprovals()
        {
            var pending = await _liquidationService.GetPendingApprovalsAsync();
            return View(pending);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActOnLiquidationRequest(int requestId, bool approved, string? notes)
        {
            var result = await _liquidationService.ActOnLiquidationRequestAsync(requestId, approved, notes, CurrentAdminId, ClientIp);
            if (!result.Succeeded && result.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
                return NotFound();

            TempData[result.TempDataKey] = result.Message;
            return RedirectToAction(nameof(LiquidationApprovals));
        }
    }

    public class LiquidationMonitorViewModel
    {
        public string? UserId { get; set; }
        public string? UserEmail { get; set; }
        public decimal CurrentDebt { get; set; }
        public decimal CollateralEth { get; set; }
        public decimal CollateralValueUsd { get; set; }
        public decimal HealthFactor { get; set; }
        public string RiskLevel { get; set; } = "Healthy";
    }
}
