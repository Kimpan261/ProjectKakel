using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public class IdempotencyService : IIdempotencyService
    {
        private readonly ApplicationDbContext _context;

        public IdempotencyService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IdempotencyCheckResult?> GetExistingResultAsync(string userId, string idempotencyKey)
        {
            var keyHash = HashKey(idempotencyKey);
            var record = await _context.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.UserId == userId && r.KeyHash == keyHash && r.ExpiresAt > DateTime.UtcNow);

            if (record == null) return null;
            return new IdempotencyCheckResult(record.ResponseStatusCode, record.ResponseBody);
        }

        public async Task RecordAsync(string userId, string idempotencyKey, int statusCode, string? responseBody = null)
        {
            var keyHash = HashKey(idempotencyKey);

            // Guard: only insert if not already present (concurrent requests)
            var exists = await _context.IdempotencyRecords
                .AnyAsync(r => r.UserId == userId && r.KeyHash == keyHash);

            if (!exists)
            {
                _context.IdempotencyRecords.Add(new IdempotencyRecord
                {
                    UserId = userId,
                    KeyHash = keyHash,
                    ResponseStatusCode = statusCode,
                    ResponseBody = responseBody,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddHours(24)
                });
                await _context.SaveChangesAsync();
            }
        }

        private static string HashKey(string key)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            return Convert.ToHexString(bytes);
        }
    }
}
