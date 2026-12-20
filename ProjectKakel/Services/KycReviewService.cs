using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IKycReviewService
    {
        Task<List<ApplicationUser>> GetComplianceQueueAsync(string? searchQuery);
        Task<ServiceResult> ApproveComplianceAsync(string userId, string type, string adminUserId, string? ipAddress);
        Task<List<ApplicationUser>> GetPendingKycQueueAsync();
        Task<ServiceResult> ApproveKycAsync(string userId);
        Task<ServiceResult> RejectKycAsync(string userId, string reason);
        Task<KycDocumentData?> GetKycDocumentForAdminAsync(string userId, string adminUserId, string? ipAddress);
    }

    public class KycReviewService : IKycReviewService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IOutboxService _outbox;
        private readonly IAdminUserService _adminUserService;
        private readonly IKycDocumentStorageService _kycStorage;

        public KycReviewService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IOutboxService outbox,
            IAdminUserService adminUserService,
            IKycDocumentStorageService kycStorage)
        {
            _context = context;
            _userManager = userManager;
            _outbox = outbox;
            _adminUserService = adminUserService;
            _kycStorage = kycStorage;
        }

        public async Task<List<ApplicationUser>> GetComplianceQueueAsync(string? searchQuery)
        {
            var query = _userManager.Users
                .AsNoTracking()
                .Where(u => !u.IdentityVerified || !u.AMLPassed);

            if (!string.IsNullOrEmpty(searchQuery))
            {
                query = query.Where(u => u.Email != null && u.Email.Contains(searchQuery));
            }

            return await query.ToListAsync();
        }

        public async Task<ServiceResult> ApproveComplianceAsync(string userId, string type, string adminUserId, string? ipAddress)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return ServiceResult.Fail("User not found.");

            string message;
            if (type == "Identity")
            {
                user.IdentityVerified = true;
                user.KycStatus = KycStatus.Approved;
                await _adminUserService.LogActionAsync(adminUserId, "Identity Verification", $"Admin verified identity for {user.Email}", ipAddress);
                message = $"Identity verified for {user.Email}.";
            }
            else if (type == "AML")
            {
                user.AMLPassed = true;
                await _adminUserService.LogActionAsync(adminUserId, "AML Verification", $"Admin cleared AML review for {user.Email}", ipAddress);
                message = $"AML passed for {user.Email}.";
            }
            else
            {
                return ServiceResult.Fail("Unknown compliance verification type.");
            }

            await _userManager.UpdateAsync(user);
            return ServiceResult.Ok(message);
        }

        public async Task<List<ApplicationUser>> GetPendingKycQueueAsync()
        {
            return await _userManager.Users
                .AsNoTracking()
                .Where(u => u.KycStatus == KycStatus.PendingReview)
                .OrderBy(u => u.UserName)
                .ToListAsync();
        }

        public async Task<ServiceResult> ApproveKycAsync(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return ServiceResult.Fail("User not found.");

            user.KycStatus = KycStatus.Approved;
            user.IdentityVerified = true;
            user.AMLPassed = true;
            await _userManager.UpdateAsync(user);

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                userId,
                "Your identity has been verified. Your account is now fully activated.",
                "Success"));

            if (!string.IsNullOrEmpty(user.Email))
            {
                await _outbox.PublishAsync("Email:KycStatusChanged", new KycStatusEmailPayload(
                    user.Email, KycStatus.Approved));
            }

            await _context.SaveChangesAsync();
            return ServiceResult.Ok($"KYC approved for {user.Email}");
        }

        public async Task<ServiceResult> RejectKycAsync(string userId, string reason)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return ServiceResult.Fail("User not found.");

            user.KycStatus = KycStatus.Rejected;
            user.KycRejectionReason = reason;
            await _userManager.UpdateAsync(user);

            await _outbox.PublishAsync("Notification", new NotificationPayload(
                userId,
                $"Your KYC submission was not approved. Reason: {reason}. Please re-submit with correct documents.",
                "Error"));

            if (!string.IsNullOrEmpty(user.Email))
            {
                await _outbox.PublishAsync("Email:KycStatusChanged", new KycStatusEmailPayload(
                    user.Email, KycStatus.Rejected, reason));
            }

            await _context.SaveChangesAsync();
            return ServiceResult.Ok($"KYC rejected for {user.Email}");
        }

        public async Task<KycDocumentData?> GetKycDocumentForAdminAsync(string userId, string adminUserId, string? ipAddress)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || string.IsNullOrWhiteSpace(user.KycDocumentPath)) return null;

            var doc = await _kycStorage.ReadAsync(user.KycDocumentPath);
            if (doc != null)
            {
                await _adminUserService.LogActionAsync(
                    adminUserId,
                    "KYC Document Accessed",
                    $"Admin accessed encrypted KYC document for {user.Email}",
                    ipAddress);
            }

            return doc;
        }
    }
}
