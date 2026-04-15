using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace ProjectKakel.Services
{
    public class CachedPriceOracleService : IPriceOracleService
    {
        private readonly IPriceOracleService _innerService;
        private readonly IDistributedCache _cache;
        private readonly ILogger<CachedPriceOracleService> _logger;
        private const string CacheKey = "LatestEthPriceUsd";

        public CachedPriceOracleService(IPriceOracleService innerService, IDistributedCache cache, ILogger<CachedPriceOracleService> logger)
        {
            _innerService = innerService;
            _cache = cache;
            _logger = logger;
        }

        public async Task<decimal> GetLatestEthPriceUsdAsync()
        {
            var cachedPrice = await _cache.GetStringAsync(CacheKey);
            if (cachedPrice != null)
            {
                if (decimal.TryParse(cachedPrice, out decimal price))
                {
                    _logger.LogDebug("Returning cached ETH price: ${Price}", price);
                    return price;
                }
            }

            var livePrice = await _innerService.GetLatestEthPriceUsdAsync();

            var cacheOptions = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30) // Price is valid for 30s
            };

            await _cache.SetStringAsync(CacheKey, livePrice.ToString(), cacheOptions);
            _logger.LogInformation("Cached new ETH price: ${Price}", livePrice);

            return livePrice;
        }
    }
}
