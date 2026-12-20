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
                var stripeEvent = EventUtility.ConstructEvent(json, stripeSignature, webhookSecret);

                if (stripeEvent.Type == "checkout.session.completed")
                {
                    var session = stripeEvent.Data.Object as Session;
                    if (session == null) return false;

                    var userId = session.Metadata.GetValueOrDefault("userId");
                    if (string.IsNullOrEmpty(userId)) return false;

                    if (!decimal.TryParse(
                        session.Metadata.GetValueOrDefault("amount"),
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var amount) || amount <= 0)
                    {
                        _logger.LogWarning("Invalid Stripe deposit amount metadata for event {EventId}", stripeEvent.Id);
                        return false;
                    }

                    await CreditUserAccountAsync(userId, amount, stripeEvent.Id);
                    _logger.LogInformation("Stripe deposit of ${Amount} processed for user {UserId} (event {EventId})", amount, userId, stripeEvent.Id);
                }

                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature validation failed.");
                return false;
            }
        }

        private async Task CreditUserAccountAsync(string userId, decimal amount, string stripeEventId)
        {
            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ledger = scope.ServiceProvider.GetRequiredService<ITransactionLedgerService>();
            var outbox = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyService>();

            // Deduplicate retried Stripe webhook deliveries
            var idempotencyKey = $"stripe:webhook:{stripeEventId}";
            if (await idempotency.GetExistingResultAsync(userId, idempotencyKey) != null)
            {
                _logger.LogInformation("Duplicate Stripe webhook {EventId} ignored for user {UserId}", stripeEventId, userId);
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
                    $"Stripe Deposit — Event {stripeEventId}",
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
                await idempotency.RecordAsync(userId, idempotencyKey, StatusCodes.Status200OK, stripeEventId);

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
