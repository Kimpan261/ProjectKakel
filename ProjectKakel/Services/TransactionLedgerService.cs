using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public record ServiceResult(bool Succeeded, string Message)
    {
        public static ServiceResult Ok(string message) => new(true, message);
        public static ServiceResult Fail(string message) => new(false, message);
    }

    public interface ITransactionLedgerService
    {
        Task<Transactions> AddTransactionAsync(
            string userId,
            decimal amount,
            TransactionType type,
            string description,
            string categoryName,
            string statusName = "Completed",
            string impactStatus = "Yes",
            string? fallbackCategoryName = null);
    }

    public class TransactionLedgerService : ITransactionLedgerService
    {
        private readonly ApplicationDbContext _context;
        private readonly IMemoryCache _cache;

        private const string CategoriesCacheKey = "Ledger:TransactionCategories";
        private const string StatusesCacheKey   = "Ledger:TransactionStatuses";
        private const string ImpactsCacheKey    = "Ledger:AssetImpacts";

        public TransactionLedgerService(ApplicationDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<Transactions> AddTransactionAsync(
            string userId,
            decimal amount,
            TransactionType type,
            string description,
            string categoryName,
            string statusName = "Completed",
            string impactStatus = "Yes",
            string? fallbackCategoryName = null)
        {
            var categories = await GetLookupAsync(
                CategoriesCacheKey,
                () => _context.TransactionCategories.AsNoTracking()
                    .Where(c => c.CategoryName != null)
                    .ToDictionaryAsync(c => c.CategoryName!, c => c.Id, StringComparer.OrdinalIgnoreCase));

            var statuses = await GetLookupAsync(
                StatusesCacheKey,
                () => _context.TransactionStatuses.AsNoTracking()
                    .Where(s => s.StatusName != null)
                    .ToDictionaryAsync(s => s.StatusName!, s => s.Id, StringComparer.OrdinalIgnoreCase));

            var impacts = await GetLookupAsync(
                ImpactsCacheKey,
                () => _context.AssetImpacts.AsNoTracking()
                    .Where(i => i.ImpactStatus != null)
                    .ToDictionaryAsync(i => i.ImpactStatus!, i => i.Id, StringComparer.OrdinalIgnoreCase));

            if (!categories.TryGetValue(categoryName, out var categoryId) &&
                (fallbackCategoryName == null || !categories.TryGetValue(fallbackCategoryName, out categoryId)))
            {
                categoryId = categories.Values.FirstOrDefault();
            }

            if (!statuses.TryGetValue(statusName, out var statusId))
            {
                statusId = statuses.Values.FirstOrDefault();
            }

            if (!impacts.TryGetValue(impactStatus, out var impactId))
            {
                impactId = impacts.Values.FirstOrDefault();
            }

            var transaction = new Transactions
            {
                UserId = userId,
                Amount = amount,
                Date = DateTime.UtcNow,
                Type = type,
                Description = description,
                TransactionCategoryId = categoryId,
                TransactionStatusId = statusId,
                IsAssetImpactingId = impactId
            };

            _context.Transactions.Add(transaction);
            return transaction;
        }

        private async Task<Dictionary<string, int>> GetLookupAsync(
            string cacheKey,
            Func<Task<Dictionary<string, int>>> factory)
        {
            if (_cache.TryGetValue(cacheKey, out Dictionary<string, int>? cached) && cached != null && cached.Count > 0)
            {
                return cached;
            }

            var data = await factory();
            if (data.Count > 0)
            {
                _cache.Set(cacheKey, data, TimeSpan.FromMinutes(30));
            }
            return data;
        }
    }
}
