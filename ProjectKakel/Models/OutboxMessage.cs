namespace ProjectKakel.Models
{
    /// <summary>
    /// Transactional Outbox: stores domain events (notifications, audit entries) to be
    /// dispatched asynchronously by the OutboxProcessorJob. Written in the same DB transaction
    /// as the financial operation, guaranteeing at-least-once delivery.
    /// </summary>
    public class OutboxMessage
    {
        public int Id { get; set; }

        /// <summary>Event type discriminator — e.g. "Notification", "AuditLog".</summary>
        public required string Type { get; set; }

        /// <summary>JSON payload for the event, structure depends on Type.</summary>
        public required string Payload { get; set; }

        /// <summary>When this message was written to the outbox.</summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Set by OutboxProcessorJob once the message has been dispatched.</summary>
        public DateTime? ProcessedAt { get; set; }

        /// <summary>Retry counter — processing is retried up to 3 times on failure.</summary>
        public int RetryCount { get; set; } = 0;

        /// <summary>Last processing error, if any.</summary>
        public string? Error { get; set; }
    }
}
