namespace ProjectKakel.Services
{
    /// <summary>
    /// Provides idempotency guarantees for financial POST operations.
    /// Clients send an X-Idempotency-Key header; the service deduplicates repeat submissions.
    /// </summary>
    public interface IIdempotencyService
    {
        /// <summary>
        /// Checks whether the given key has already been processed for this user.
        /// </summary>
        /// <returns>The stored record, or null if this is a fresh request.</returns>
        Task<IdempotencyCheckResult?> GetExistingResultAsync(string userId, string idempotencyKey);

        /// <summary>
        /// Records a processed key so future duplicate requests can be detected.
        /// </summary>
        Task RecordAsync(string userId, string idempotencyKey, int statusCode, string? responseBody = null);
    }

    public sealed record IdempotencyCheckResult(int StatusCode, string? Body);
}
