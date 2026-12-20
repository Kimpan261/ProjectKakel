using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    /// <summary>
    /// Writes domain events to the transactional outbox table.
    /// Must be called within the same DbContext SaveChanges as the financial operation.
    /// </summary>
    public interface IOutboxService
    {
        Task PublishAsync(string type, object payload);
    }

    // ── Well-known payload types ──────────────────────────────────────────────

    public sealed record NotificationPayload(string UserId, string Message, string Type);
    public sealed record BroadcastPayload(string Message, string Type);
    public sealed record AuditPayload(string UserId, string Action, string Detail);

    // ── Async Email Outbox payloads ───────────────────────────────────────────

    public sealed record LoanApprovedEmailPayload(string Email, decimal Amount, decimal CollateralEth);
    public sealed record LoanRepaidEmailPayload(string Email, decimal Amount, bool FullRepayment, decimal Remaining);
    public sealed record KycStatusEmailPayload(string Email, KycStatus NewStatus, string? RejectionReason = null);
    public sealed record DepositConfirmedEmailPayload(string Email, decimal Amount);
    public sealed record WithdrawalRequestedEmailPayload(string Email, decimal Amount, string Destination);
    public sealed record WithdrawalApprovedEmailPayload(string Email, decimal Amount, string ReferenceId, string Mode);
}
