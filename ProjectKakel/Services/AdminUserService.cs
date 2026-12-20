using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Hubs;
using ProjectKakel.Models;
using ProjectKakel.Models.ViewModels;

namespace ProjectKakel.Services
{
    public interface IAdminUserService
    {
        Task<AdminDashboardViewModel> GetDashboardStatsAsync();
        Task<List<ApplicationUser>> SearchUsersAsync(string? searchQuery);
        Task<(ApplicationUser? User, IList<string> Roles)> GetUserDetailsAsync(string id);
        Task<ServiceResult> UpdateUserBalancesAsync(string id, decimal availableBalance, decimal investedBalance, decimal currentDebt, decimal ethereumBalance, decimal stakedEthereum, string adminUserId, string? ipAddress);
        Task<ServiceResult> ToggleUserLockoutAsync(string id, string adminUserId, string? ipAddress);
        Task<ServiceResult> BroadcastMessageAsync(string message, string? type, string targetGroup, string adminUserId, string? ipAddress);
        Task<List<SystemSetting>> GetOrSeedSettingsAsync();
        Task<(bool HasChanges, string Message)> SaveSettingsAsync(IDictionary<int, string> updates, string adminUserId, string? ipAddress);
        Task<(List<AuditLog> Logs, int TotalPages)> GetAuditLogsAsync(string? searchStr, int page, int pageSize = 20);
        Task LogActionAsync(string adminUserId, string action, string description, string? ipAddress);
    }

    public class AdminUserService : IAdminUserService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<NotificationHub> _hubContext;

        public AdminUserService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IHubContext<NotificationHub> hubContext)
        {
            _context = context;
            _userManager = userManager;
            _hubContext = hubContext;
        }

        public async Task<AdminDashboardViewModel> GetDashboardStatsAsync()
        {
            var userStatsList = await _userManager.Users
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalUsers = g.Count(),
                    VerifiedUsers = g.Count(u => u.IdentityVerified && u.AMLPassed),
                    KycPendingCount = g.Count(u => u.KycStatus == KycStatus.PendingReview),
                    TotalAvailableFiat = g.Sum(u => u.AvailableBalance),
                    TotalInvestedFiat = g.Sum(u => u.InvestedBalance),
                    TotalOutstandingDebt = g.Sum(u => u.CurrentDebt),
                    TotalPlatformEthereum = g.Sum(u => u.EthereumBalance),
                    TotalStakedEthereum = g.Sum(u => u.StakedEthereum)
                })
                .ToListAsync();

            var userStats = userStatsList.FirstOrDefault();

            var loanStatsList = await _context.LoanRecords
                .AsNoTracking()
                .Where(l => l.Status == LoanStatus.Active)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    TotalActiveLoans = g.Count(),
                    TotalLoanOutstanding = g.Sum(l => l.OutstandingBalance)
                })
                .ToListAsync();

            var loanStats = loanStatsList.FirstOrDefault();

            var recentActivity = await _context.AuditLogs
                .AsNoTracking()
                .Include(a => a.User)
                .OrderByDescending(a => a.Timestamp)
                .Take(8)
                .ToListAsync();

            var totalUsers = userStats?.TotalUsers ?? 0;
            var verifiedUsers = userStats?.VerifiedUsers ?? 0;

            return new AdminDashboardViewModel
            {
                TotalUsers = totalUsers,
                VerifiedUsers = verifiedUsers,
                UnverifiedUsers = totalUsers - verifiedUsers,
                TotalAvailableFiat = userStats?.TotalAvailableFiat ?? 0m,
                TotalInvestedFiat = userStats?.TotalInvestedFiat ?? 0m,
                TotalOutstandingDebt = userStats?.TotalOutstandingDebt ?? 0m,
                TotalPlatformEthereum = userStats?.TotalPlatformEthereum ?? 0m,
                TotalStakedEthereum = userStats?.TotalStakedEthereum ?? 0m,
                RecentActivity = recentActivity,
                KycPendingCount = userStats?.KycPendingCount ?? 0,
                TotalActiveLoans = loanStats?.TotalActiveLoans ?? 0,
                TotalLoanOutstanding = loanStats?.TotalLoanOutstanding ?? 0m
            };
        }

        public async Task<List<ApplicationUser>> SearchUsersAsync(string? searchQuery)
        {
            var query = _userManager.Users.AsNoTracking();
            if (!string.IsNullOrEmpty(searchQuery))
            {
                query = query.Where(u =>
                    (u.Email != null && u.Email.Contains(searchQuery)) ||
                    (u.UserName != null && u.UserName.Contains(searchQuery)));
            }
            return await query.ToListAsync();
        }

        public async Task<(ApplicationUser? User, IList<string> Roles)> GetUserDetailsAsync(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return (null, Array.Empty<string>());

            var roles = await _userManager.GetRolesAsync(user);
            return (user, roles);
        }

        public async Task<ServiceResult> UpdateUserBalancesAsync(
            string id,
            decimal availableBalance,
            decimal investedBalance,
            decimal currentDebt,
            decimal ethereumBalance,
            decimal stakedEthereum,
            string adminUserId,
            string? ipAddress)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return ServiceResult.Fail("User not found.");

            var oldBalances = $"Avail: {user.AvailableBalance}, Inv: {user.InvestedBalance}, Debt: {user.CurrentDebt}, ETH: {user.EthereumBalance}, Staked ETH: {user.StakedEthereum}";

            user.AvailableBalance = availableBalance;
            user.InvestedBalance = investedBalance;
            user.CurrentDebt = currentDebt;
            user.EthereumBalance = ethereumBalance;
            user.StakedEthereum = stakedEthereum;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded) return ServiceResult.Fail("Failed to update balances.");

            var newBalances = $"Avail: {availableBalance}, Inv: {investedBalance}, Debt: {currentDebt}, ETH: {ethereumBalance}, Staked ETH: {stakedEthereum}";
            await LogActionAsync(adminUserId, "Update User Balances", $"Changed balances for {user.Email}. Old: [{oldBalances}] New: [{newBalances}]", ipAddress);

            return ServiceResult.Ok("User balances updated successfully.");
        }

        public async Task<ServiceResult> ToggleUserLockoutAsync(string id, string adminUserId, string? ipAddress)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return ServiceResult.Fail("User not found.");

            if (await _userManager.IsLockedOutAsync(user))
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
                await LogActionAsync(adminUserId, "Unban User", $"Removed lockout for user {user.Email}", ipAddress);
                return ServiceResult.Ok("User unbanned.");
            }

            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
            await LogActionAsync(adminUserId, "Ban User", $"Locked out user {user.Email}", ipAddress);
            return ServiceResult.Ok("User banned.");
        }

        public async Task<ServiceResult> BroadcastMessageAsync(string message, string? type, string targetGroup, string adminUserId, string? ipAddress)
        {
            if (string.IsNullOrWhiteSpace(message))
                return ServiceResult.Fail("Message is required.");

            List<string> userIds;
            if (targetGroup == "Admins")
            {
                var admins = await _userManager.GetUsersInRoleAsync("Admin");
                userIds = admins.Select(u => u.Id).ToList();
            }
            else
            {
                var query = _userManager.Users.AsNoTracking();
                query = targetGroup switch
                {
                    "VerifiedUsers"   => query.Where(u => u.IdentityVerified && u.AMLPassed),
                    "UnverifiedUsers" => query.Where(u => !u.IdentityVerified || !u.AMLPassed),
                    "Investors"       => query.Where(u => u.InvestedBalance > 0),
                    "Borrowers"       => query.Where(u => u.CurrentDebt > 0),
                    "Stakers"         => query.Where(u => u.StakedEthereum > 0),
                    _                 => query
                };
                userIds = await query.Select(u => u.Id).ToListAsync();
            }

            if (userIds.Count == 0)
                return ServiceResult.Fail("No users found in the selected target group.");

            var notifications = userIds.Select(uid => new Notification
            {
                UserId = uid,
                Message = message,
                Type = type ?? "Info",
                CreatedAt = DateTime.UtcNow,
                IsRead = false
            }).ToList();

            _context.Notifications.AddRange(notifications);
            await _context.SaveChangesAsync();

            await _hubContext.Clients.All.SendAsync("ReceiveNotification", "Admin", message);
            await LogActionAsync(adminUserId, "Broadcast Message", $"Sent message to {userIds.Count} users in group '{targetGroup}': \"{message}\" (Type: {type})", ipAddress);

            return ServiceResult.Ok($"Successfully broadcasted message to {userIds.Count} users in the {targetGroup} group.");
        }

        public async Task<List<SystemSetting>> GetOrSeedSettingsAsync()
        {
            var settings = await _context.SystemSettings.AsNoTracking().OrderBy(s => s.Key).ToListAsync();
            if (settings.Count > 0) return settings;

            var defaults = new List<SystemSetting>
            {
                new() { Key = "MaintenanceMode", Value = "False", Type = "Boolean", Description = "Put platform into maintenance mode" },
                new() { Key = "StakingYieldRate", Value = "8.5", Type = "Number", Description = "Annual percentage yield for ETH staking" },
                new() { Key = "PlatformFeePercent", Value = "1.5", Type = "Number", Description = "Fee taken from borrowing operations" },
                new() { Key = "ContactEmail", Value = "support@projectkakel.com", Type = "Text", Description = "Main support email address" }
            };

            _context.SystemSettings.AddRange(defaults);
            await _context.SaveChangesAsync();

            return defaults.OrderBy(s => s.Key).ToList();
        }

        public async Task<(bool HasChanges, string Message)> SaveSettingsAsync(IDictionary<int, string> updates, string adminUserId, string? ipAddress)
        {
            var settings = await _context.SystemSettings.ToListAsync();
            bool hasChanges = false;

            foreach (var setting in settings)
            {
                if (updates.TryGetValue(setting.Id, out var newValue) &&
                    !string.IsNullOrEmpty(newValue) &&
                    setting.Value != newValue)
                {
                    var oldVal = setting.Value;
                    setting.Value = newValue;
                    setting.LastUpdated = DateTime.UtcNow;
                    hasChanges = true;

                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = adminUserId,
                        Action = "Update Setting",
                        Description = $"Changed {setting.Key} from '{oldVal}' to '{newValue}'",
                        Timestamp = DateTime.UtcNow,
                        IpAddress = ipAddress
                    });
                }
            }

            if (hasChanges)
            {
                await _context.SaveChangesAsync();
                return (true, "System settings updated successfully.");
            }

            return (false, "No changes were made.");
        }

        public async Task<(List<AuditLog> Logs, int TotalPages)> GetAuditLogsAsync(string? searchStr, int page, int pageSize = 20)
        {
            var query = _context.AuditLogs.AsNoTracking().Include(a => a.User).AsQueryable();

            if (!string.IsNullOrEmpty(searchStr))
            {
                query = query.Where(a =>
                    (a.Action != null && a.Action.Contains(searchStr)) ||
                    (a.Description != null && a.Description.Contains(searchStr)) ||
                    (a.User != null && a.User.Email != null && a.User.Email.Contains(searchStr)));
            }

            query = query.OrderByDescending(a => a.Timestamp);

            var totalRecords = await query.CountAsync();
            var logs = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            var totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);

            return (logs, totalPages);
        }

        public async Task LogActionAsync(string adminUserId, string action, string description, string? ipAddress)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                UserId = adminUserId,
                Action = action,
                Description = description,
                Timestamp = DateTime.UtcNow,
                IpAddress = ipAddress
            });
            await _context.SaveChangesAsync();
        }
    }
}
