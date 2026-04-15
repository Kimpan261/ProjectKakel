using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Polly;

namespace ProjectKakel.Services
{
    public class RealPriceOracleService : IPriceOracleService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<RealPriceOracleService> _logger;
        private readonly IAsyncPolicy<decimal> _fallbackPolicy;

        public RealPriceOracleService(IHttpClientFactory httpClientFactory, ILogger<RealPriceOracleService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;

            // Define a fallback policy: if the primary source fails, use the secondary source
            _fallbackPolicy = Policy<decimal>
                .Handle<Exception>()
                .FallbackAsync(async (ct) => 
                {
                    _logger.LogWarning("Primary price source (CoinGecko) failed. Switching to backup.");
                    return await GetPriceFromCryptoCompareAsync();
                });
        }

        public async Task<decimal> GetLatestEthPriceUsdAsync()
        {
            try
            {
                return await _fallbackPolicy.ExecuteAsync(() => GetPriceFromCoinGeckoAsync());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Both primary and backup price sources failed.");
                // Absolute safety fallback - returning a "stale" but safe value if everything is offline
                return 3000.00m; 
            }
        }

        private async Task<decimal> GetPriceFromCoinGeckoAsync()
        {
            _logger.LogInformation("Fetching ETH price from CoinGecko...");
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            // CoinGecko public API: No key required for small volumes
            var response = await client.GetAsync("https://api.coingecko.com/api/v3/simple/price?ids=ethereum&vs_currencies=usd");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            
            if (doc.RootElement.TryGetProperty("ethereum", out var eth) && eth.TryGetProperty("usd", out var price))
            {
                return price.GetDecimal();
            }

            throw new Exception("Invalid response format from CoinGecko.");
        }

        private async Task<decimal> GetPriceFromCryptoCompareAsync()
        {
            _logger.LogInformation("Fetching ETH price from CryptoCompare (Backup)...");
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            // CryptoCompare public API (Single price fetch)
            var response = await client.GetAsync("https://min-api.cryptocompare.com/data/price?fsym=ETH&tsyms=USD");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            
            if (doc.RootElement.TryGetProperty("USD", out var usd))
            {
                return usd.GetDecimal();
            }

            throw new Exception("Invalid response format from CryptoCompare.");
        }
    }
}
