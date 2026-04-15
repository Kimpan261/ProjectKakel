namespace ProjectKakel.Services
{
    public interface IPriceOracleService
    {
        /// <summary>Gets the current USD price of Ethereum from a secure source.</summary>
        Task<decimal> GetLatestEthPriceUsdAsync();
    }

    public class MockPriceOracleService : IPriceOracleService
    {
        private readonly ILogger<MockPriceOracleService> _logger;
        private readonly Random _random = new Random();

        public MockPriceOracleService(ILogger<MockPriceOracleService> logger)
        {
            _logger = logger;
        }

        public async Task<decimal> GetLatestEthPriceUsdAsync()
        {
            // In a real app, this would call Chainlink or a CEX API (Binance/Coinbase)
            // For this demo, we use a stable base price with slight volatility
            await Task.Delay(100); // Simulate network latency
            
            decimal basePrice = 3250.00m;
            decimal volatility = (decimal)(_random.NextDouble() * 20 - 10); // +/- $10
            
            var price = Math.Round(basePrice + volatility, 2);
            _logger.LogInformation("Oracle ETH Price Fetch: ${Price}", price);
            
            return price;
        }
    }
}
