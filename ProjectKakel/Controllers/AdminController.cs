using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Filters;
using ProjectKakel.Hubs;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize(Policy = "RequireAdmin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly IOutboxService _outbox;
        private readonly IEmailNotificationService _email;
        private readonly IPriceOracleService _oracle;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IHubContext<NotificationHub> hubContext,
            IOutboxService outbox,
            IEmailNotificationService email,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _hubContext = hubContext;
            _outbox = outbox;
            _email = email;
            _oracle = oracle;
        }

        public async Task<IActionResult> Index()
        {
            var usersQuery = _userManager.Users;

            var model = new ProjectKakel.Models.ViewModels.AdminDashboardViewModel
            {
                TotalUsers = await usersQuery.CountAsync(),
                VerifiedUsers = await usersQuery.CountAsync(u => u.IdentityVerified && u.AMLPassed),
                UnverifiedUsers = await usersQuery.CountAsync(u => !u.IdentityVerified || !u.AMLPassed),
                
                TotalAvailableFiat = await usersQuery.SumAsync(u => u.AvailableBalance),
                TotalInvestedFiat = await usersQuery.SumAsync(u => u.InvestedBalance),
                TotalOutstandingDebt = await usersQuery.SumAsync(u => u.CurrentDebt),
                
                TotalPlatformEthereum = await usersQuery.SumAsync(u => u.EthereumBalance),
                TotalStakedEthereum = await usersQuery.SumAsync(u => u.StakedEthereum),
                
                RecentActivity = await _context.AuditLogs
                                        .Include(a => a.User)
                                        .OrderByDescending(a => a.Timestamp)
                                        .Take(8)
                                        .ToListAsync(),

                KycPendingCount = await _userManager.Users.CountAsync(u => u.KycStatus == KycStatus.PendingReview),
                TotalActiveLoans = await _context.LoanRecords.CountAsync(l => l.Status == LoanStatus.Active),
                TotalLoanOutstanding = await _context.LoanRecords
                                            .Where(l => l.Status == LoanStatus.Active)
                                            .SumAsync(l => l.OutstandingBalance)
            };

            return View(model);
        }


        // ==========================================
        // USER MANAGEMENT
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Users(string searchQuery)
        {
            var usersQuery = _userManager.Users.AsQueryable();

            if (!string.IsNullOrEmpty(searchQuery))
            {
                usersQuery = usersQuery.Where(u => (u.Email != null && u.Email.Contains(searchQuery)) || (u.UserName != null && u.UserName.Contains(searchQuery)));
            }

            var users = await usersQuery.ToListAsync();
            ViewData["SearchQuery"] = searchQuery;

            return View(users);
        }

        [HttpGet]
        public async Task<IActionResult> UserDetails(string id)
        {
            if (string.IsNullOrEmpty(id)) return NotFound();

            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var roles = await _userManager.GetRolesAsync(user);
            ViewData["Roles"] = roles;

            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUserBalances(string id, decimal availableBalance, decimal investedBalance, decimal currentDebt, decimal ethereumBalance, decimal stakedEthereum)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            // Log the old balances
            var oldBalances = $"Avail: {user.AvailableBalance}, Inv: {user.InvestedBalance}, Debt: {user.CurrentDebt}, ETH: {user.EthereumBalance}, Staked ETH: {user.StakedEthereum}";

            user.AvailableBalance = availableBalance;
            user.InvestedBalance = investedBalance;
            user.CurrentDebt = currentDebt;
            user.EthereumBalance = ethereumBalance;
            user.StakedEthereum = stakedEthereum;

            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                var newBalances = $"Avail: {availableBalance}, Inv: {investedBalance}, Debt: {currentDebt}, ETH: {ethereumBalance}, Staked ETH: {stakedEthereum}";
                await LogAction(user.Id, "Update User Balances", $"Changed balances for {user.Email}. Old: [{oldBalances}] New: [{newBalances}]");
                TempData["SuccessMessage"] = "User balances updated successfully.";
            }
            else
            {
                TempData["ErrorMessage"] = "Failed to update balances.";
            }

            return RedirectToAction(nameof(UserDetails), new { id = user.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserLockout(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (await _userManager.IsLockedOutAsync(user))
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
                await LogAction(user.Id, "Unban User", $"Removed lockout for user {user.Email}");
                TempData["SuccessMessage"] = "User unbanned.";
            }
            else
            {
                // Lockout for 100 years
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
                await LogAction(user.Id, "Ban User", $"Locked out user {user.Email}");
                TempData["SuccessMessage"] = "User banned.";
            }

            return RedirectToAction(nameof(UserDetails), new { id = user.Id });
        }


        // ==========================================
        // COMPLIANCE QUEUE
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> ComplianceQueue(string searchQuery)
        {
            var unverifiedUsersQuery = _userManager.Users.Where(u => !u.IdentityVerified || !u.AMLPassed);

            if (!string.IsNullOrEmpty(searchQuery))
            {
                unverifiedUsersQuery = unverifiedUsersQuery.Where(u => u.Email != null && u.Email.Contains(searchQuery));
            }

            var users = await unverifiedUsersQuery.ToListAsync();
            ViewData["SearchQuery"] = searchQuery;

            return View(users);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveCompliance(string id, string type)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (type == "Identity")
            {
                user.IdentityVerified = true;
                user.KycStatus = KycStatus.Approved;
                await LogAction(user.Id, "Identity Verification", $"Admin verified identity for {user.Email}");
                TempData["SuccessMessage"] = $"Identity verified for {user.Email}.";
            }
            else if (type == "AML")
            {
                user.AMLPassed = true;
                await LogAction(user.Id, "AML Verification", $"Admin cleared AML review for {user.Email}");
                TempData["SuccessMessage"] = $"AML passed for {user.Email}.";
            }

            await _userManager.UpdateAsync(user);

            // Redirect back to either the queue or the user details page if preferred.
            return RedirectToAction(nameof(ComplianceQueue));
        }

        // ==========================================
        // NOTIFICATIONS
        // ==========================================
        [HttpGet]
        public IActionResult BroadcastMessage()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BroadcastMessage(string message, string type, string targetGroup)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                ModelState.AddModelError("", "Message is required.");
                return View();
            }

            var query = _userManager.Users.AsQueryable();

            // Apply filtering based on targetGroup
            switch (targetGroup)
            {
                case "VerifiedUsers":
                    query = query.Where(u => u.IdentityVerified && u.AMLPassed);
                    break;
                case "UnverifiedUsers":
                    query = query.Where(u => !u.IdentityVerified || !u.AMLPassed);
                    break;
                case "Investors":
                    query = query.Where(u => u.InvestedBalance > 0);
                    break;
                case "Borrowers":
                    query = query.Where(u => u.CurrentDebt > 0);
                    break;
                case "Stakers":
                    query = query.Where(u => u.StakedEthereum > 0);
                    break;
                // "Admins" requires a role check, which we do post-query below
                // "AllUsers" doesn't need any filtering
            }

            var users = await query.ToListAsync();

            // Handle role-based filtering (Admins) which can't be done directly in the simple IQueryable above easily depending on the Identity setup
            if (targetGroup == "Admins")
            {
                var adminUsers = await _userManager.GetUsersInRoleAsync("Admin");
                users = adminUsers.ToList();
            }

            if (!users.Any())
            {
                ModelState.AddModelError("", "No users found in the selected target group.");
                return View();
            }

            var notifications = new List<Notification>();

            foreach (var user in users)
            {
                notifications.Add(new Notification
                {
                    UserId = user.Id,
                    Message = message,
                    Type = type ?? "Info",
                    CreatedAt = DateTime.UtcNow,
                    IsRead = false
                });
            }

            _context.Notifications.AddRange(notifications);
            await _context.SaveChangesAsync();

            // Push real-time signal to all connected clients via SignalR
            await _hubContext.Clients.All.SendAsync("ReceiveNotification", "Admin", message);

            await LogAction("System", "Broadcast Message", $"Sent message to {users.Count} users in group '{targetGroup}': \"{message}\" (Type: {type})");
            TempData["SuccessMessage"] = $"Successfully broadcasted message to {users.Count} users in the {targetGroup} group.";

            return RedirectToAction(nameof(Index));
        }

        // ==========================================
        // SYSTEM SETTINGS
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> Settings()
        {
            var settings = await _context.SystemSettings.OrderBy(s => s.Key).ToListAsync();
            
            // If empty, create some default settings for demonstration
            if (!settings.Any())
            {
                var defaultSettings = new List<SystemSetting>
                {
                    new SystemSetting { Key = "MaintenanceMode", Value = "False", Type = "Boolean", Description = "Put platform into maintenance mode" },
                    new SystemSetting { Key = "StakingYieldRate", Value = "8.5", Type = "Number", Description = "Annual percentage yield for ETH staking" },
                    new SystemSetting { Key = "PlatformFeePercent", Value = "1.5", Type = "Number", Description = "Fee taken from borrowing operations" },
                    new SystemSetting { Key = "ContactEmail", Value = "support@projectkakel.com", Type = "Text", Description = "Main support email address" }
                };
                
                _context.SystemSettings.AddRange(defaultSettings);
                await _context.SaveChangesAsync();
                
                settings = defaultSettings.OrderBy(s => s.Key).ToList();
            }

            return View(settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSettings(IFormCollection form)
        {
            var settings = await _context.SystemSettings.ToListAsync();
            bool hasChanges = false;
            
            foreach (var setting in settings)
            {
                var newValue = form[$"setting_{setting.Id}"].ToString();
                if (!string.IsNullOrEmpty(newValue) && setting.Value != newValue)
                {
                    var oldVal = setting.Value;
                    setting.Value = newValue;
                    setting.LastUpdated = DateTime.UtcNow;
                    hasChanges = true;
                    
                    await LogAction("System", "Update Setting", $"Changed {setting.Key} from '{oldVal}' to '{newValue}'");
                }
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "System settings updated successfully.";
            }
            else
            {
                TempData["InfoMessage"] = "No changes were made.";
            }

            return RedirectToAction(nameof(Settings));
        }

        // ==========================================
        // AUDIT LOGS
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> AuditLogs(string searchStr, int page = 1)
        {
            int pageSize = 20;
            var query = _context.AuditLogs.Include(a => a.User).AsQueryable();

            if (!string.IsNullOrEmpty(searchStr))
            {
                query = query.Where(a => a.Action.Contains(searchStr) || 
                                         (a.Description != null && a.Description.Contains(searchStr)) || 
                                         (a.User != null && a.User.Email != null && a.User.Email.Contains(searchStr)));
            }

            // Descending order to show latest first
            query = query.OrderByDescending(a => a.Timestamp);

            int totalRecords = await query.CountAsync();
            var logs = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            ViewData["SearchStr"] = searchStr;
            ViewData["CurrentPage"] = page;
            ViewData["TotalPages"] = (int)Math.Ceiling((double)totalRecords / pageSize);

            return View(logs);
        }

        // ==========================================
        // HELPER METHOD FOR AUDIT LOGS
        // ==========================================
        private async Task LogAction(string affectedUserId, string action, string description)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            var log = new AuditLog
            {
                UserId = currentUser?.Id ?? "System", // Admin who did it
                Action = action,
                Description = description,
                Timestamp = DateTime.UtcNow,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };
            
            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        // ── KYC Review Queue ──────────────────────────────────────────────────

        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> KycQueue()
        {
            var pending = await _userManager.Users
                .Where(u => u.KycStatus == KycStatus.PendingReview)
                .OrderBy(u => u.UserName)
                .ToListAsync();
            return View(pending);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> ApproveKyc(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            user.KycStatus = KycStatus.Approved;
            user.IdentityVerified = true;
            user.AMLPassed = true;
            await _userManager.UpdateAsync(user);

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                userId,
                "Your identity has been verified. Your account is now fully activated.",
                "Success"));
            await _context.SaveChangesAsync();

            await _email.SendKycStatusChangedAsync(user.Email!, KycStatus.Approved);
            TempData["StatusMessage"] = $"KYC approved for {user.Email}";
            return RedirectToAction(nameof(KycQueue));
        }

        [HttpPost, ValidateAntiForgeryToken]
        [ServiceFilter(typeof(AuditActionFilter))]
        public async Task<IActionResult> RejectKyc(string userId, string reason)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            user.KycStatus = KycStatus.Rejected;
            user.KycRejectionReason = reason;
            await _userManager.UpdateAsync(user);

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                userId,
                $"Your KYC submission was not approved. Reason: {reason}. Please re-submit with correct documents.",
                "Error"));
            await _context.SaveChangesAsync();

            await _email.SendKycStatusChangedAsync(user.Email!, KycStatus.Rejected, reason);
            TempData["StatusMessage"] = $"KYC rejected for {user.Email}";
            return RedirectToAction(nameof(KycQueue));
        }
        
        // ── Liquidation Monitor ──────────────────────────────────────────────
        
        [HttpGet]
        public async Task<IActionResult> LiquidationMonitor()
        {
            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var borrowers = await _userManager.Users
                .Where(u => u.CurrentDebt > 0)
                .OrderByDescending(u => u.CurrentDebt)
                .ToListAsync();

            var monitorList = borrowers.Select(u => {
                decimal collateralValue = u.EthereumBalance * ethPrice;
                decimal healthFactor = collateralValue > 0 ? u.CurrentDebt / collateralValue : decimal.MaxValue;
                return new LiquidationMonitorViewModel
                {
                    UserId = u.Id,
                    UserEmail = u.Email,
                    CurrentDebt = u.CurrentDebt,
                    CollateralEth = u.EthereumBalance,
                    CollateralValueUsd = collateralValue,
                    HealthFactor = healthFactor,
                    RiskLevel = healthFactor >= 0.8m ? "Critical" : (healthFactor >= 0.7m ? "Warning" : "Healthy")
                };
            }).ToList();

            ViewBag.EthPrice = ethPrice;
            return View(monitorList);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TriggerLiquidation(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            decimal collateralValue = user.EthereumBalance * ethPrice;
            decimal healthFactor = collateralValue > 0 ? user.CurrentDebt / collateralValue : decimal.MaxValue;

            if (healthFactor < 0.8m)
            {
                TempData["ErrorMessage"] = "User is not in the liquidation zone (Health Factor < 0.8).";
                return RedirectToAction(nameof(LiquidationMonitor));
            }

            var admin = await _userManager.GetUserAsync(User);
            
            // SECURITY POLICY: If debt > $5,000, require Multi-Admin Approval
            if (user.CurrentDebt > 5000)
            {
                var request = new LiquidationRequest
                {
                    UserId = user.Id,
                    DebtAmount = user.CurrentDebt,
                    CollateralEthAmount = user.EthereumBalance,
                    EthPriceAtRequest = ethPrice,
                    RequestedByAdminId = admin?.Id ?? "System",
                    Status = LiquidationRequestStatus.Pending,
                    Notes = $"High-value liquidation requested. Health Factor: {healthFactor:F4}"
                };
                _context.LiquidationRequests.Add(request);
                await _context.SaveChangesAsync();

                await LogAction(user.Id, "Liquidation Requested", $"Admin {admin?.Email} requested liquidation for debt of ${user.CurrentDebt:N2}. Routed to approvals queue.");
                TempData["InfoMessage"] = "High-value liquidation routed to Multi-Admin Approval queue.";
            }
            else
            {
                // Immediate Execution for small loans
                await ExecuteLiquidationInternal(user, ethPrice, admin?.Id ?? "System");
                TempData["SuccessMessage"] = "Liquidation executed successfully.";
            }

            return RedirectToAction(nameof(LiquidationMonitor));
        }

        [HttpGet]
        public async Task<IActionResult> LiquidationApprovals()
        {
            var pending = await _context.LiquidationRequests
                .Include(r => r.User)
                .Where(r => r.Status == LiquidationRequestStatus.Pending)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();
            return View(pending);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActOnLiquidationRequest(int requestId, bool approved, string notes)
        {
            var request = await _context.LiquidationRequests.FindAsync(requestId);
            if (request == null || request.Status != LiquidationRequestStatus.Pending) return NotFound();

            var admin = await _userManager.GetUserAsync(User);
            if (request.RequestedByAdminId == admin?.Id)
            {
                TempData["ErrorMessage"] = "Self-approval is not permitted for institutional safety.";
                return RedirectToAction(nameof(LiquidationApprovals));
            }

            request.ApprovedByAdminId = admin?.Id;
            request.ActedAt = DateTime.UtcNow;
            request.Notes = string.IsNullOrEmpty(notes) ? request.Notes : $"{request.Notes} | Approver Note: {notes}";
            
            if (approved)
            {
                request.Status = LiquidationRequestStatus.Approved;
                var user = await _userManager.FindByIdAsync(request.UserId);
                var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
                
                await ExecuteLiquidationInternal(user!, ethPrice, admin?.Id ?? "System");
                request.Status = LiquidationRequestStatus.Executed;
                TempData["SuccessMessage"] = "Liquidation approved and executed.";
            }
            else
            {
                request.Status = LiquidationRequestStatus.Rejected;
                TempData["InfoMessage"] = "Liquidation request rejected.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(LiquidationApprovals));
        }

        private async Task ExecuteLiquidationInternal(ApplicationUser user, decimal ethPrice, string executorId)
        {
            // Simple liquidation: burn ETH collateral to pay debt
            decimal ethToLiquidate = user.CurrentDebt / ethPrice;
            decimal leftoverEth = Math.Max(0, user.EthereumBalance - ethToLiquidate);
            
            decimal debtCleared = user.CurrentDebt;
            user.EthereumBalance = leftoverEth;
            user.CurrentDebt = 0;

            await _userManager.UpdateAsync(user);

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                user.Id,
                $"Your position was liquidated due to collateral value drop. Debt cleared: ${debtCleared:N2}.",
                "Error"));

            // Server-side Push Notification trigger
            await _outbox.PublishAsync("PushNotification", new
            {
                userId = user.Id,
                title = "Liquidation Alert",
                body = $"Your position was liquidated. ${debtCleared:N2} debt cleared.",
                icon = "/img/icons/icon-192x192.png"
            });

            await LogAction(user.Id, "Liquidation Executed", $"Liquidation executed by {executorId}. Debt cleared: ${debtCleared:N2}. Leftover ETH: {leftoverEth:F4}");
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
