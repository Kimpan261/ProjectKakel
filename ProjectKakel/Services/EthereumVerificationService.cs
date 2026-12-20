using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace ProjectKakel.Services
{
    public sealed record OnChainTxVerificationResult(
        bool IsVerifiedOnChain,
        bool Rejected,
        string Message,
        decimal? ConfirmedEthAmount = null,
        string? ConfirmedSender = null);

    public interface IEthereumVerificationService
    {
        Task<OnChainTxVerificationResult> VerifyDepositTransactionAsync(
            string txHash,
            string expectedToAddress,
            decimal expectedEthAmount);
    }

    /// <summary>
    /// Verifies Ethereum deposit transactions against a JSON-RPC endpoint (defaults to Ethereum Sepolia testnet).
    /// Set Crypto:RequireOnChainVerification=true in production to strictly reject unconfirmed/sandbox hashes.
    /// </summary>
    public class EthereumVerificationService : IEthereumVerificationService
    {
        private const string DefaultSepoliaRpcUrl = "https://ethereum-sepolia-rpc.publicnode.com";
        private static readonly BigInteger WeiPerEth = BigInteger.Parse("1000000000000000000");

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<EthereumVerificationService> _logger;

        public EthereumVerificationService(
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            ILogger<EthereumVerificationService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _config = config;
            _logger = logger;
        }

        public async Task<OnChainTxVerificationResult> VerifyDepositTransactionAsync(
            string txHash,
            string expectedToAddress,
            decimal expectedEthAmount)
        {
            var rpcUrl = _config["Crypto:EthereumRpcUrl"];
            if (string.IsNullOrWhiteSpace(rpcUrl)) rpcUrl = DefaultSepoliaRpcUrl;
            var strictMode = _config.GetValue<bool>("Crypto:RequireOnChainVerification", false);

            try
            {
                var client = _httpClientFactory.CreateClient("EthereumRpc");

                var txResult = await CallRpcAsync(client, rpcUrl, "eth_getTransactionByHash", txHash);
                if (txResult == null || txResult.Value.ValueKind == JsonValueKind.Null)
                {
                    if (strictMode)
                    {
                        return new(false, true, $"Transaction {txHash} was not found on Ethereum Sepolia.");
                    }
                    return new(false, false, "Testnet Sandbox Mode (tx not found on Sepolia)");
                }

                var toAddr = txResult.Value.TryGetProperty("to", out var toEl) ? toEl.GetString() : null;
                var fromAddr = txResult.Value.TryGetProperty("from", out var fromEl) ? fromEl.GetString() : null;
                var valueHex = txResult.Value.TryGetProperty("value", out var valEl) ? valEl.GetString() : "0x0";

                if (!string.Equals(toAddr, expectedToAddress, StringComparison.OrdinalIgnoreCase))
                {
                    return new(false, true, $"On-chain recipient ({toAddr ?? "none"}) does not match platform custody wallet ({expectedToAddress}).");
                }

                var receipt = await CallRpcAsync(client, rpcUrl, "eth_getTransactionReceipt", txHash);
                var statusHex = receipt.HasValue && receipt.Value.ValueKind == JsonValueKind.Object && receipt.Value.TryGetProperty("status", out var stEl)
                    ? stEl.GetString()
                    : null;

                if (!string.Equals(statusHex, "0x1", StringComparison.OrdinalIgnoreCase))
                {
                    return new(false, true, $"Transaction {txHash} is pending or failed on-chain (status: {statusHex ?? "pending"}).");
                }

                var confirmedEth = HexWeiToEth(valueHex);
                if (confirmedEth < expectedEthAmount)
                {
                    return new(false, true, $"On-chain ETH value ({confirmedEth:F6} ETH) is less than claimed deposit ({expectedEthAmount:F6} ETH).");
                }

                return new(true, false, "On-Chain Verified on Sepolia", confirmedEth, fromAddr);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Sepolia RPC verification error for {TxHash}", txHash);
                if (strictMode)
                {
                    return new(false, true, "Unable to verify transaction on Ethereum Sepolia right now. Please try again.");
                }
                return new(false, false, "Testnet Sandbox Mode (RPC unavailable)");
            }
        }

        private static async Task<JsonElement?> CallRpcAsync(HttpClient client, string rpcUrl, string method, string txHash)
        {
            var payload = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                method,
                @params = new[] { txHash },
                id = 1
            });

            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var resp = await client.PostAsync(rpcUrl, content);
            resp.EnsureSuccessStatusCode();

            var body = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("result", out var result))
            {
                return result.Clone();
            }
            return null;
        }

        public static decimal HexWeiToEth(string? hexWei)
        {
            if (string.IsNullOrWhiteSpace(hexWei)) return 0m;
            var cleaned = hexWei.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? hexWei[2..] : hexWei;
            if (string.IsNullOrEmpty(cleaned)) return 0m;

            // Prefix '0' so BigInteger parses as unsigned positive value
            if (!BigInteger.TryParse("0" + cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var wei))
                return 0m;

            var whole = BigInteger.DivRem(wei, WeiPerEth, out var remainder);
            return (decimal)whole + ((decimal)remainder / 1_000_000_000_000_000_000m);
        }
    }
}
