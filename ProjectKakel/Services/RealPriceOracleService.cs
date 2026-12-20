using System.Globalization;
using System.Text.Json;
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

            _fallbackPolicy = Policy<decimal>
                .Handle<Exception>()
                .FallbackAsync(async (_) =>
                {
                    _logger.LogWarning("Primary price source (Coinbase) failed. Switching to backup (CoinGecko).");
                    return await GetPriceFromCoinGeckoAsync();
                });
        }

        public async Task<decimal> GetLatestEthPriceUsdAsync()
        {
            try
            {
                return await _fallbackPolicy.ExecuteAsync(GetPriceFromCoinbaseAsync);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Both primary and backup ETH price sources failed. Using stale safety fallback.");
                return 3000.00m;
            }
        }

        private async Task<decimal> GetPriceFromCoinbaseAsync()
        {
            var client = _httpClientFactory.CreateClient("PriceOracle");
            var response = await client.GetAsync("https://api.coinbase.com/v2/prices/ETH-USD/spot");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("amount", out var amountEl) &&
                decimal.TryParse(amountEl.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var price) &&
                price > 0)
            {
                return price;
            }

            throw new InvalidOperationException("Invalid response format from Coinbase.");
        }

        private async Task<decimal> GetPriceFromCoinGeckoAsync()
        {
            var client = _httpClientFactory.CreateClient("PriceOracle");
            var response = await client.GetAsync("https://api.coingecko.com/api/v3/simple/price?ids=ethereum&vs_currencies=usd");
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("ethereum", out var eth) &&
                eth.TryGetProperty("usd", out var price))
            {
                return price.GetDecimal();
            }

            throw new InvalidOperationException("Invalid response format from CoinGecko.");
        }
    }
}
