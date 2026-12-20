using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Controllers;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public record LiquidationActionResult(bool Succeeded, string TempDataKey, string Message);

    public interface ILiquidationService
    {
        Task<(List<LiquidationMonitorViewModel> Borrowers, decimal EthPrice)> GetLiquidationMonitorAsync();
        Task<LiquidationActionResult> TriggerLiquidationAsync(string userId, string adminUserId, string? adminEmail, string? ipAddress);
        Task<List<LiquidationRequest>> GetPendingApprovalsAsync();
        Task<LiquidationActionResult> ActOnLiquidationRequestAsync(int requestId, bool approved, string? notes, string adminUserId, string? ipAddress);
    }

    public class LiquidationService : ILiquidationService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IOutboxService _outbox;
        private readonly IPriceOracleService _oracle;
        private readonly IAdminUserService _adminUserService;

        public LiquidationService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IOutboxService outbox,
            IPriceOracleService oracle,
            IAdminUserService adminUserService)
        {
            _context = context;
            _userManager = userManager;
            _outbox = outbox;
            _oracle = oracle;
            _adminUserService = adminUserService;
        }

        public async Task<(List<LiquidationMonitorViewModel> Borrowers, decimal EthPrice)> GetLiquidationMonitorAsync()
        {
            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var borrowers = await _userManager.Users
                .AsNoTracking()
                .Where(u => u.CurrentDebt > 0)
                .OrderByDescending(u => u.CurrentDebt)
                .ToListAsync();

            var monitorList = borrowers.Select(u =>
            {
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

            return (monitorList, ethPrice);
        }

        public async Task<LiquidationActionResult> TriggerLiquidationAsync(string userId, string adminUserId, string? adminEmail, string? ipAddress)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return new(false, "ErrorMessage", "User not found.");

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            decimal collateralValue = user.EthereumBalance * ethPrice;
            decimal healthFactor = collateralValue > 0 ? user.CurrentDebt / collateralValue : decimal.MaxValue;

            if (healthFactor < 0.8m)
                return new(false, "ErrorMessage", "User is not in the liquidation zone (Health Factor < 0.8).");

            if (user.CurrentDebt > 5000m)
            {
                var request = new LiquidationRequest
                {
                    UserId = user.Id,
                    DebtAmount = user.CurrentDebt,
                    CollateralEthAmount = user.EthereumBalance,
                    EthPriceAtRequest = ethPrice,
                    RequestedByAdminId = adminUserId,
                    Status = LiquidationRequestStatus.Pending,
                    Notes = $"High-value liquidation requested. Health Factor: {healthFactor:F4}"
                };
                _context.LiquidationRequests.Add(request);
                await _context.SaveChangesAsync();

                await _adminUserService.LogActionAsync(adminUserId, "Liquidation Requested",
                    $"Admin {adminEmail} requested liquidation for debt of ${user.CurrentDebt:N2}. Routed to approvals queue.", ipAddress);

                return new(true, "InfoMessage", "High-value liquidation routed to Multi-Admin Approval queue.");
            }

            await ExecuteLiquidationInternalAsync(user, ethPrice, adminUserId, ipAddress);
            return new(true, "SuccessMessage", "Liquidation executed successfully.");
        }

        public async Task<List<LiquidationRequest>> GetPendingApprovalsAsync()
        {
            return await _context.LiquidationRequests
                .AsNoTracking()
                .Include(r => r.User)
                .Where(r => r.Status == LiquidationRequestStatus.Pending)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();
        }

        public async Task<LiquidationActionResult> ActOnLiquidationRequestAsync(int requestId, bool approved, string? notes, string adminUserId, string? ipAddress)
        {
            var request = await _context.LiquidationRequests.FindAsync(requestId);
            if (request == null || request.Status != LiquidationRequestStatus.Pending)
                return new(false, "ErrorMessage", "Liquidation request not found or already processed.");

            if (request.RequestedByAdminId == adminUserId)
                return new(false, "ErrorMessage", "Self-approval is not permitted for institutional safety.");

            request.ApprovedByAdminId = adminUserId;
            request.ActedAt = DateTime.UtcNow;
            request.Notes = string.IsNullOrEmpty(notes) ? request.Notes : $"{request.Notes} | Approver Note: {notes}";

            if (approved)
            {
                var user = await _userManager.FindByIdAsync(request.UserId);
                if (user == null) return new(false, "ErrorMessage", "Target user no longer exists.");

                var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
                await ExecuteLiquidationInternalAsync(user, ethPrice, adminUserId, ipAddress);
                request.Status = LiquidationRequestStatus.Executed;
                await _context.SaveChangesAsync();
                return new(true, "SuccessMessage", "Liquidation approved and executed.");
            }

            request.Status = LiquidationRequestStatus.Rejected;
            await _context.SaveChangesAsync();
            return new(true, "InfoMessage", "Liquidation request rejected.");
        }

        private async Task ExecuteLiquidationInternalAsync(ApplicationUser user, decimal ethPrice, string executorId, string? ipAddress)
        {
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

            await _outbox.PublishAsync("PushNotification", new
            {
                userId = user.Id,
                title = "Liquidation Alert",
                body = $"Your position was liquidated. ${debtCleared:N2} debt cleared.",
                icon = "/img/icons/icon-192x192.png"
            });

            await _adminUserService.LogActionAsync(executorId, "Liquidation Executed",
                $"Liquidation executed by {executorId}. Debt cleared: ${debtCleared:N2}. Leftover ETH: {leftoverEth:F4}", ipAddress);
        }
    }
}
