namespace ProjectKakel.Services
{
    /// <summary>
    /// Writes domain events to the transactional outbox table.
    /// Must be called within the same DbContext SaveChanges as the financial operation.
    /// </summary>
    public interface IOutboxService
    {
        /// <summary>
        /// Queues a domain event for async processing. The event is written to the
        /// OutboxMessages table — not dispatched immediately.
        /// </summary>
        /// <param name="type">Event type (e.g. "Notification", "AuditLog").</param>
        /// <param name="payload">Serialisable object that describes the event.</param>
        Task PublishAsync(string type, object payload);
    }

    // ── Well-known payload types ──────────────────────────────────────────────

    /// <summary>Payload for queuing an in-app notification to a user.</summary>
    public sealed record NotificationPayload(string UserId, string Message, string Type);

    /// <summary>Payload for queuing a broadcast notification to all users.</summary>
    public sealed record BroadcastPayload(string Message, string Type);

    /// <summary>Payload for queuing an audit log entry.</summary>
    public sealed record AuditPayload(string UserId, string Action, string Detail);
}
