using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Stripe;

namespace ProjectKakel.Services
{
    public sealed record PayoutResult(
        bool Succeeded,
        string ReferenceId,
        string Mode,
        string Message);

    public interface IPayoutProviderService
    {
        Task<PayoutResult> ExecuteFiatPayoutAsync(
            int transactionId,
            decimal amountUsd,
            string destinationAccount,
            string? userEmail = null);

        Task<PayoutResult> BroadcastEthWithdrawalAsync(
            string userId,
            decimal ethAmount,
            string destinationWalletAddress);
    }

    /// <summary>
    /// Outbound payout abstraction for Fiat (Stripe Payouts API) and Ethereum (Custody Signer API).
    /// Runs in safe Sandbox mode by default; enable live execution via Payouts:EnableLiveStripePayouts
    /// and Crypto:EnableLiveEthBroadcast in production configuration.
    /// </summary>
    public class StripeAndCustodyPayoutService : IPayoutProviderService
    {
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<StripeAndCustodyPayoutService> _logger;

        public StripeAndCustodyPayoutService(
            IConfiguration config,
            IHttpClientFactory httpClientFactory,
            ILogger<StripeAndCustodyPayoutService> logger)
        {
            _config = config;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<PayoutResult> ExecuteFiatPayoutAsync(
            int transactionId,
            decimal amountUsd,
            string destinationAccount,
            string? userEmail = null)
        {
            var enableLive = _config.GetValue<bool>("Payouts:EnableLiveStripePayouts", false);
            var stripeKey = _config["Stripe:SecretKey"];

            if (!enableLive || string.IsNullOrWhiteSpace(stripeKey) || stripeKey.Contains("REPLACE_WITH"))
            {
                var sandboxRef = $"po_sandbox_{transactionId}_{Guid.NewGuid():N}"[..28];
                _logger.LogInformation(
                    "Sandbox fiat payout executed for Tx #{TxId}: ${Amount:N2} -> {Destination} (Ref: {Ref})",
                    transactionId, amountUsd, destinationAccount, sandboxRef);
                return new PayoutResult(true, sandboxRef, "Sandbox", $"Sandbox payout recorded ({sandboxRef}).");
            }

            try
            {
                var client = new StripeClient(stripeKey);
                var payoutService = new PayoutService(client);
                var options = new PayoutCreateOptions
                {
                    Amount = (long)Math.Round(amountUsd * 100m, MidpointRounding.AwayFromZero),
                    Currency = "usd",
                    Description = $"ProjectKakel Fiat Withdrawal #{transactionId} -> {destinationAccount}",
                    Metadata = new Dictionary<string, string>
                    {
                        ["transactionId"] = transactionId.ToString(),
                        ["destinationAccount"] = destinationAccount,
                        ["userEmail"] = userEmail ?? string.Empty
                    }
                };
                var requestOptions = new RequestOptions
                {
                    IdempotencyKey = $"fiat_payout_tx_{transactionId}"
                };

                var payout = await payoutService.CreateAsync(options, requestOptions);
                _logger.LogInformation(
                    "Live Stripe payout created for Tx #{TxId}: {PayoutId} (${Amount:N2})",
                    transactionId, payout.Id, amountUsd);
                return new PayoutResult(true, payout.Id, "StripeLive", $"Stripe payout initiated ({payout.Id}).");
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe fiat payout failed for Tx #{TxId}", transactionId);
                return new PayoutResult(false, string.Empty, "StripeLive", $"Stripe payout failed: {ex.StripeError?.Message ?? ex.Message}");
            }
        }

        public async Task<PayoutResult> BroadcastEthWithdrawalAsync(
            string userId,
            decimal ethAmount,
            string destinationWalletAddress)
        {
            var enableLive = _config.GetValue<bool>("Crypto:EnableLiveEthBroadcast", false);
            var signerUrl = _config["Crypto:CustodySignerUrl"];

            if (!enableLive || string.IsNullOrWhiteSpace(signerUrl))
            {
                var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}:{ethAmount}:{destinationWalletAddress}:{Guid.NewGuid():N}"));
                var sandboxHash = "0x" + Convert.ToHexString(hashBytes).ToLowerInvariant();
                _logger.LogInformation(
                    "Sandbox ETH withdrawal broadcast for user {UserId}: {Eth:F4} ETH -> {Destination} (Tx: {TxHash})",
                    userId, ethAmount, destinationWalletAddress, sandboxHash);
                return new PayoutResult(true, sandboxHash, "Sandbox", $"Sandbox ETH broadcast simulated ({sandboxHash[..14]}...).");
            }

            try
            {
                var client = _httpClientFactory.CreateClient("CustodySigner");
                var payload = JsonSerializer.Serialize(new
                {
                    userId,
                    ethAmount,
                    destinationAddress = destinationWalletAddress,
                    network = _config["Crypto:Network"] ?? "sepolia",
                    idempotencyKey = $"eth_wd_{userId}_{Guid.NewGuid():N}"
                });

                using var req = new HttpRequestMessage(HttpMethod.Post, signerUrl)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };

                var apiKey = _config["Crypto:CustodyApiKey"];
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.Headers.Add("X-Api-Key", apiKey);
                }

                using var resp = await client.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();

                if (!resp.IsSuccessStatusCode)
                {
                    _logger.LogError("Custody signer returned HTTP {Status}: {Body}", (int)resp.StatusCode, body);
                    return new PayoutResult(false, string.Empty, "CustodyLive", $"Custody signer rejected ETH withdrawal (HTTP {(int)resp.StatusCode}).");
                }

                using var doc = JsonDocument.Parse(body);
                var txHash = doc.RootElement.TryGetProperty("txHash", out var txEl) ? txEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(txHash))
                {
                    return new PayoutResult(false, string.Empty, "CustodyLive", "Custody signer did not return a transaction hash.");
                }

                return new PayoutResult(true, txHash, "CustodyLive", $"ETH withdrawal broadcast on-chain ({txHash}).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Custody signer broadcast failed for user {UserId}", userId);
                return new PayoutResult(false, string.Empty, "CustodyLive", "Unable to reach ETH custody signing service. Please retry.");
            }
        }
    }
}
