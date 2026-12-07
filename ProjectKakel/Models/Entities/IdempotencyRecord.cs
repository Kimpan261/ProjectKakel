namespace ProjectKakel.Models
{
    /// <summary>
    /// Tracks processed idempotency keys to prevent double-submission of financial operations.
    /// </summary>
    public class IdempotencyRecord
    {
        public int Id { get; set; }

        /// <summary>The authenticated user's Id who submitted the request.</summary>
        public required string UserId { get; set; }

        /// <summary>
        /// SHA-256 hash of the idempotency key header supplied by the client.
        /// Stored as a hash so the raw key is never persisted.
        /// </summary>
        public required string KeyHash { get; set; }

        /// <summary>The HTTP status code returned for the original request.</summary>
        public int ResponseStatusCode { get; set; }

        /// <summary>Optional JSON payload to replay on duplicate requests.</summary>
        public string? ResponseBody { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Idempotency records expire after 24 hours.</summary>
        public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(24);
    }
}
