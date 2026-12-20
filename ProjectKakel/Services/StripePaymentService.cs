using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using Stripe;
using Stripe.Checkout;

namespace ProjectKakel.Services
{
    public interface IPaymentService
    {
        /// <summary>Creates a Stripe Checkout session for depositing fiat into the platform.</summary>
        Task<string> CreateDepositSessionAsync(string userId, decimal amount, string successUrl, string cancelUrl);

        /// <summary>Verifies a completed Stripe Checkout session directly via Stripe API and credits the user idempotently.</summary>
        Task<bool> ConfirmCheckoutSessionAsync(string sessionId, string expectedUserId);

        /// <summary>Processes an incoming Stripe webhook event.</summary>
        Task<bool> HandleWebhookAsync(string json, string stripeSignature);
    }

    public class StripePaymentService : IPaymentService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<StripePaymentService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly Polly.IAsyncPolicy _resiliencePolicy;

        public StripePaymentService(
            IConfiguration config,
            ILogger<StripePaymentService> logger,
            IServiceScopeFactory scopeFactory,
            Polly.IAsyncPolicy resiliencePolicy)
        {
            _config = config;
            _logger = logger;
            _scopeFactory = scopeFactory;
            _resiliencePolicy = resiliencePolicy;
            StripeConfiguration.ApiKey = config["Stripe:SecretKey"];
        }

        public async Task<string> CreateDepositSessionAsync(
            string userId, decimal amount, string successUrl, string cancelUrl)
        {
            var amountInCents = (long)(amount * 100);

            var options = new SessionCreateOptions
            {
                PaymentMethodTypes = new List<string> { "card" },
                LineItems = new List<SessionLineItemOptions>
                {
                    new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = "usd",
                            UnitAmount = amountInCents,
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = "Account Deposit — ProjectKakel",
                                Description = $"Deposit ${amount:N2} to your investment account"
                            }
                        },
                        Quantity = 1
                    }
                },
                Mode = "payment",
                SuccessUrl = successUrl + "?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = cancelUrl,
                ClientReferenceId = userId,
                Metadata = new Dictionary<string, string>
                {
                    ["userId"] = userId,
                    ["amount"] = amount.ToString("F2", CultureInfo.InvariantCulture)
                }
            };

            var service = new SessionService();
            var session = await _resiliencePolicy.ExecuteAsync(() => service.CreateAsync(options));
            return session.Url;
        }

        public async Task<bool> ConfirmCheckoutSessionAsync(string sessionId, string expectedUserId)
        {
            if (string.IsNullOrWhiteSpace(sessionId)) return false;

            try
            {
                var service = new SessionService();
                var session = await _resiliencePolicy.ExecuteAsync(() => service.GetAsync(sessionId));
                if (session == null || !string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
                    return false;

                var userId = session.Metadata.GetValueOrDefault("userId") ?? session.ClientReferenceId;
                if (!string.Equals(userId, expectedUserId, StringComparison.Ordinal))
                    return false;

                if (!TryResolveAmount(session.Metadata, session.AmountTotal, out var amount))
                    return false;

                await CreditUserAccountAsync(userId!, amount, $"session:{session.Id}", $"Stripe Deposit — Session {session.Id}");
                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Failed to verify Stripe Checkout session {SessionId}", sessionId);
                return false;
            }
        }

        public async Task<bool> HandleWebhookAsync(string json, string stripeSignature)
        {
            var webhookSecret = _config["Stripe:WebhookSecret"];
            if (string.IsNullOrEmpty(webhookSecret))
            {
                _logger.LogWarning("Stripe webhook secret not configured.");
                return false;
            }

            try
            {
                var stripeEvent = EventUtility.ConstructEvent(
                    json, stripeSignature, webhookSecret, throwOnApiVersionMismatch: false);

                if (stripeEvent.Type == "checkout.session.completed")
                {
                    var session = stripeEvent.Data.Object as Session;
                    if (session == null) return false;

                    var userId = session.Metadata.GetValueOrDefault("userId") ?? session.ClientReferenceId;
                    if (string.IsNullOrEmpty(userId)) return false;

                    if (!TryResolveAmount(session.Metadata, session.AmountTotal, out var amount))
                    {
                        _logger.LogWarning("Invalid Stripe deposit amount metadata for event {EventId}", stripeEvent.Id);
                        return false;
                    }

                    // Shared key with ConfirmCheckoutSessionAsync prevents double-credit if both Success redirect and webhook fire
                    await CreditUserAccountAsync(userId, amount, $"session:{session.Id}", $"Stripe Deposit — Session {session.Id}");
                    _logger.LogInformation("Stripe checkout deposit of ${Amount} processed for user {UserId}", amount, userId);
                }
                else if (stripeEvent.Type == "payment_intent.succeeded")
                {
                    var intent = stripeEvent.Data.Object as PaymentIntent;
                    if (intent == null) return false;

                    var userId = intent.Metadata.GetValueOrDefault("userId");
                    if (string.IsNullOrEmpty(userId)) return true; // Ignore intents without ProjectKakel user metadata

                    if (!TryResolveAmount(intent.Metadata, intent.AmountReceived > 0 ? intent.AmountReceived : intent.Amount, out var amount))
                        return false;

                    await CreditUserAccountAsync(userId, amount, $"pi:{intent.Id}", $"Stripe Deposit — Payment {intent.Id}");
                    _logger.LogInformation("Stripe PaymentIntent deposit of ${Amount} processed for user {UserId} ({IntentId})", amount, userId, intent.Id);
                }

                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature validation failed.");
                return false;
            }
        }

        private static bool TryResolveAmount(Dictionary<string, string>? metadata, long? amountInCents, out decimal amount)
        {
            if (metadata != null &&
                metadata.TryGetValue("amount", out var raw) &&
                decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) &&
                amount > 0)
            {
                return true;
            }

            if (amountInCents.HasValue && amountInCents.Value > 0)
            {
                amount = amountInCents.Value / 100m;
                return true;
            }

            amount = 0m;
            return false;
        }

        private async Task CreditUserAccountAsync(string userId, decimal amount, string referenceKey, string description)
        {
            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ledger = scope.ServiceProvider.GetRequiredService<ITransactionLedgerService>();
            var outbox = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyService>();

            var idempotencyKey = $"stripe:{referenceKey}";
            if (await idempotency.GetExistingResultAsync(userId, idempotencyKey) != null)
            {
                _logger.LogInformation("Duplicate Stripe credit {Ref} ignored for user {UserId}", referenceKey, userId);
                return;
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null) return;

            await using var tx = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.AvailableBalance += amount;
                await userManager.UpdateAsync(user);

                await ledger.AddTransactionAsync(
                    userId,
                    amount,
                    TransactionType.Credit,
                    description,
                    categoryName: "Deposit",
                    statusName: "Completed",
                    impactStatus: "No");

                await outbox.PublishAsync("Notification", new NotificationPayload(
                    userId,
                    $"Your deposit of ${amount:N2} has been received and credited to your account.",
                    "Success"));

                if (!string.IsNullOrEmpty(user.Email))
                {
                    await outbox.PublishAsync("Email:DepositConfirmed", new DepositConfirmedEmailPayload(
                        user.Email, amount));
                }

                await db.SaveChangesAsync();
                await idempotency.RecordAsync(userId, idempotencyKey, StatusCodes.Status200OK, referenceKey);

                if (tx != null) await tx.CommitAsync();
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }
        }
    }
}
