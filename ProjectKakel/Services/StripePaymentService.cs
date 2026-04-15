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
                    ["amount"] = amount.ToString("F2")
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

                    var amount = decimal.Parse(session.Metadata.GetValueOrDefault("amount") ?? "0");

                    await CreditUserAccountAsync(userId, amount);
                    _logger.LogInformation("Stripe deposit of ${Amount} credited to user {UserId}", amount, userId);
                }

                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature validation failed.");
                return false;
            }
        }

        private async Task CreditUserAccountAsync(string userId, decimal amount)
        {
            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider
                .GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ProjectKakel.Models.ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ProjectKakel.Data.ApplicationDbContext>();
            var outbox = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var email = scope.ServiceProvider.GetRequiredService<IEmailNotificationService>();

            var user = await userManager.FindByIdAsync(userId);
            if (user == null) return;

            user.AvailableBalance += amount;
            await userManager.UpdateAsync(user);

            // Transactions is in global namespace (no namespace declaration in Transactions.cs)
            db.Transactions.Add(new Transactions
            {
                UserId = userId,
                Amount = amount,
                Date = DateTime.UtcNow,
                Type = TransactionType.Credit,
                Description = "Stripe Deposit — Session confirmed",
                TransactionCategoryId = 1,
                TransactionStatusId = 2,
                IsAssetImpactingId = 1
            });

            await outbox.PublishAsync("Notification", new NotificationPayload(
                userId,
                $"Your deposit of ${amount:N2} has been received and credited to your account.",
                "Success"));

            await email.SendDepositConfirmedAsync(user.Email!, amount);

            await db.SaveChangesAsync();
        }
    }
}
