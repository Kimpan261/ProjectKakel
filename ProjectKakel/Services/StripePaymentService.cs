using System.Globalization;
using System.Text.RegularExpressions;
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

        /// <summary>Creates a Stripe Checkout session for fiat deposit, direct crypto purchase, lending fee, or loan repayment.</summary>
        Task<string> CreateCheckoutSessionAsync(
            string userId,
            decimal amount,
            PaymentPurpose purpose,
            string successUrl,
            string cancelUrl,
            int? loanId = null);

        /// <summary>Verifies a completed Stripe Checkout session directly via Stripe API and settles it idempotently.</summary>
        Task<bool> ConfirmCheckoutSessionAsync(string sessionId, string expectedUserId);

        /// <summary>Processes an incoming Stripe webhook event (checkout.session.completed and payment_intent.succeeded).</summary>
        Task<bool> HandleWebhookAsync(string json, string stripeSignature);

        /// <summary>Deposits external Ethereum into the platform custody wallet as loan security / collateral (idempotent by txHash).</summary>
        Task<ServiceResult> DepositEthereumCollateralAsync(string userId, decimal ethAmount, string txHash, string fromWalletAddress);

        /// <summary>Platform Ethereum custody wallet address displayed to users for collateral deposits.</summary>
        string PlatformEthCustodyAddress { get; }
    }

    public class StripePaymentService : IPaymentService
    {
        private static readonly Regex EthTxHashRegex = new("^0x[0-9a-fA-F]{16,64}$", RegexOptions.Compiled);

        private readonly IConfiguration _config;
        private readonly ILogger<StripePaymentService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly Polly.IAsyncPolicy _resiliencePolicy;

        public string PlatformEthCustodyAddress =>
            _config["Crypto:PlatformEthWallet"] ?? "0x71C7656EC7ab88b098defB751B7401B5f6d8976F";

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

        public Task<string> CreateDepositSessionAsync(
            string userId, decimal amount, string successUrl, string cancelUrl) =>
            CreateCheckoutSessionAsync(userId, amount, PaymentPurpose.FiatDeposit, successUrl, cancelUrl);

        public async Task<string> CreateCheckoutSessionAsync(
            string userId,
            decimal amount,
            PaymentPurpose purpose,
            string successUrl,
            string cancelUrl,
            int? loanId = null)
        {
            var amountInCents = (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

            var (productName, productDesc) = purpose switch
            {
                PaymentPurpose.BuyEthereum   => ("Buy Ethereum (ETH) — ProjectKakel", $"Instant card purchase of ${amount:N2} worth of ETH at live market rate"),
                PaymentPurpose.LendingFee    => ("Lending Origination Fee — ProjectKakel", $"Platform lending service fee (${amount:N2})"),
                PaymentPurpose.LoanRepayment => ($"Loan Repayment{(loanId.HasValue ? $" #{loanId}" : "")} — ProjectKakel", $"Card repayment of ${amount:N2} toward active crypto-backed loan"),
                _                            => ("Account Deposit — ProjectKakel", $"Deposit ${amount:N2} to your investment account")
            };

            var metadata = new Dictionary<string, string>
            {
                ["userId"] = userId,
                ["amount"] = amount.ToString("F2", CultureInfo.InvariantCulture),
                ["purpose"] = purpose.ToString()
            };
            if (loanId.HasValue)
            {
                metadata["loanId"] = loanId.Value.ToString(CultureInfo.InvariantCulture);
            }

            var options = new SessionCreateOptions
            {
                PaymentMethodTypes = new List<string> { "card" },
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = "usd",
                            UnitAmount = amountInCents,
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = productName,
                                Description = productDesc
                            }
                        },
                        Quantity = 1
                    }
                },
                Mode = "payment",
                SuccessUrl = successUrl + "?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = cancelUrl,
                ClientReferenceId = userId,
                Metadata = metadata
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

                var purpose = ResolvePurpose(session.Metadata);
                var loanId = ResolveLoanId(session.Metadata);

                await ProcessSettledPaymentAsync(userId!, amount, purpose, $"session:{session.Id}", session.Id, loanId);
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

                    var purpose = ResolvePurpose(session.Metadata);
                    var loanId = ResolveLoanId(session.Metadata);

                    await ProcessSettledPaymentAsync(userId, amount, purpose, $"session:{session.Id}", session.Id, loanId);
                    _logger.LogInformation("Stripe checkout ({Purpose}) of ${Amount} processed for user {UserId}", purpose, amount, userId);
                }
                else if (stripeEvent.Type == "payment_intent.succeeded")
                {
                    var intent = stripeEvent.Data.Object as PaymentIntent;
                    if (intent == null) return false;

                    var userId = intent.Metadata.GetValueOrDefault("userId");
                    if (string.IsNullOrEmpty(userId)) return true;

                    if (!TryResolveAmount(intent.Metadata, intent.AmountReceived > 0 ? intent.AmountReceived : intent.Amount, out var amount))
                        return false;

                    var purpose = ResolvePurpose(intent.Metadata);
                    var loanId = ResolveLoanId(intent.Metadata);

                    await ProcessSettledPaymentAsync(userId, amount, purpose, $"pi:{intent.Id}", intent.Id, loanId);
                    _logger.LogInformation("Stripe PaymentIntent ({Purpose}) of ${Amount} processed for user {UserId} ({IntentId})", purpose, amount, userId, intent.Id);
                }

                return true;
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature validation failed.");
                return false;
            }
        }

        public async Task<ServiceResult> DepositEthereumCollateralAsync(
            string userId, decimal ethAmount, string txHash, string fromWalletAddress)
        {
            if (ethAmount <= 0 || ethAmount > 1000m)
                return ServiceResult.Fail("ETH collateral deposit must be between 0.0001 and 1,000 ETH.");

            txHash = (txHash ?? string.Empty).Trim();
            if (!EthTxHashRegex.IsMatch(txHash))
                return ServiceResult.Fail("Please provide a valid Ethereum transaction hash (starting with 0x).");

            fromWalletAddress = string.IsNullOrWhiteSpace(fromWalletAddress) ? "External Wallet" : fromWalletAddress.Trim();

            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ledger = scope.ServiceProvider.GetRequiredService<ITransactionLedgerService>();
            var outbox = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyService>();
            var oracle = scope.ServiceProvider.GetRequiredService<IPriceOracleService>();
            var calc = scope.ServiceProvider.GetRequiredService<IFinancialCalculationService>();
            var ethVerifier = scope.ServiceProvider.GetService<IEthereumVerificationService>();

            var idempotencyKey = $"eth:collateral:{txHash.ToLowerInvariant()}";
            if (await idempotency.GetExistingResultAsync(userId, idempotencyKey) != null)
            {
                return ServiceResult.Fail($"Transaction hash {txHash} has already been credited.");
            }

            string verificationNote = "Verified";
            if (ethVerifier != null)
            {
                var verify = await ethVerifier.VerifyDepositTransactionAsync(txHash, PlatformEthCustodyAddress, ethAmount);
                if (verify.Rejected)
                {
                    return ServiceResult.Fail(verify.Message);
                }

                verificationNote = verify.Message;
                if (verify.IsVerifiedOnChain && verify.ConfirmedEthAmount.HasValue)
                {
                    ethAmount = verify.ConfirmedEthAmount.Value;
                }
                if (verify.IsVerifiedOnChain && !string.IsNullOrEmpty(verify.ConfirmedSender))
                {
                    fromWalletAddress = verify.ConfirmedSender;
                }
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null) return ServiceResult.Fail("User not found.");

            var ethPrice = await oracle.GetLatestEthPriceUsdAsync();
            var usdValue = Math.Round(ethAmount * ethPrice, 2);
            var addedBorrowCapacity = calc.CalculateLoanToValue(ethAmount, ethPrice);

            await using var tx = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync()
                : null;

            try
            {
                user.EthereumBalance += ethAmount;
                user.EthereumCostBasisUsd += usdValue;
                await userManager.UpdateAsync(user);

                await ledger.AddTransactionAsync(
                    userId,
                    usdValue,
                    TransactionType.Credit,
                    $"ETH Security Deposit [{verificationNote}]: +{ethAmount:F4} ETH (${usdValue:N2} @ ${ethPrice:N2}) | From: {fromWalletAddress} | Tx: {txHash}",
                    categoryName: "Deposit",
                    statusName: "Completed",
                    impactStatus: "Yes");

                await outbox.PublishAsync("Notification", new NotificationPayload(
                    userId,
                    $"Received {ethAmount:F4} ETH (${usdValue:N2}) as security collateral ({verificationNote}). Borrowing capacity increased by +${addedBorrowCapacity:N2}.",
                    "Success"));

                await db.SaveChangesAsync();
                await idempotency.RecordAsync(userId, idempotencyKey, StatusCodes.Status200OK, txHash);

                if (tx != null) await tx.CommitAsync();
                return ServiceResult.Ok($"Deposited {ethAmount:F4} ETH (${usdValue:N2}) into security collateral ({verificationNote}). Borrowing capacity +${addedBorrowCapacity:N2}!");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (tx != null) await tx.RollbackAsync();
                return ServiceResult.Fail("Concurrent balance update detected. Please retry.");
            }
            catch
            {
                if (tx != null) await tx.RollbackAsync();
                throw;
            }
        }

        private static PaymentPurpose ResolvePurpose(Dictionary<string, string>? metadata)
        {
            if (metadata != null &&
                metadata.TryGetValue("purpose", out var raw) &&
                Enum.TryParse<PaymentPurpose>(raw, ignoreCase: true, out var parsed))
            {
                return parsed;
            }
            return PaymentPurpose.FiatDeposit;
        }

        private static int? ResolveLoanId(Dictionary<string, string>? metadata)
        {
            if (metadata != null &&
                metadata.TryGetValue("loanId", out var raw) &&
                int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }
            return null;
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

        private async Task ProcessSettledPaymentAsync(
            string userId,
            decimal amount,
            PaymentPurpose purpose,
            string referenceKey,
            string externalId,
            int? loanId)
        {
            using var scope = _scopeFactory.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var ledger = scope.ServiceProvider.GetRequiredService<ITransactionLedgerService>();
            var outbox = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyService>();
            var oracle = scope.ServiceProvider.GetRequiredService<IPriceOracleService>();
            var calc = scope.ServiceProvider.GetRequiredService<IFinancialCalculationService>();

            var idempotencyKey = $"stripe:{referenceKey}";
            if (await idempotency.GetExistingResultAsync(userId, idempotencyKey) != null)
            {
                _logger.LogInformation("Duplicate Stripe settlement {Ref} ignored for user {UserId}", referenceKey, userId);
                return;
            }

            var user = await userManager.FindByIdAsync(userId);
            if (user == null) return;

            await using var tx = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync()
                : null;

            try
            {
                switch (purpose)
                {
                    case PaymentPurpose.BuyEthereum:
                    {
                        var ethPrice = await oracle.GetLatestEthPriceUsdAsync();
                        var ethPurchased = calc.ConvertFiatToEth(amount, ethPrice);

                        user.EthereumBalance += ethPurchased;
                        user.EthereumCostBasisUsd += amount;
                        await userManager.UpdateAsync(user);

                        await ledger.AddTransactionAsync(
                            userId,
                            amount,
                            TransactionType.Credit,
                            $"Stripe Crypto Purchase: ${amount:N2} → {ethPurchased:F6} ETH (@ ${ethPrice:N2}) | Ref: {externalId}",
                            categoryName: "Investment",
                            statusName: "Completed",
                            impactStatus: "Yes",
                            fallbackCategoryName: "Deposit");

                        await outbox.PublishAsync("Notification", new NotificationPayload(
                            userId,
                            $"Purchased {ethPurchased:F6} ETH (${amount:N2} @ ${ethPrice:N2}) via Stripe. Available for staking or loan collateral.",
                            "Success"));

                        if (!string.IsNullOrEmpty(user.Email))
                        {
                            await outbox.PublishAsync("Email:DepositConfirmed", new DepositConfirmedEmailPayload(user.Email, amount));
                        }
                        break;
                    }

                    case PaymentPurpose.LendingFee:
                    {
                        // Platform revenue charge — does not inflate user's spendable AvailableBalance
                        await ledger.AddTransactionAsync(
                            userId,
                            amount,
                            TransactionType.Debit,
                            $"Stripe Lending Fee Charged: ${amount:N2} | Ref: {externalId}",
                            categoryName: "Loan",
                            statusName: "Completed",
                            impactStatus: "No",
                            fallbackCategoryName: "Deposit");

                        await outbox.PublishAsync("Notification", new NotificationPayload(
                            userId,
                            $"Lending fee payment of ${amount:N2} confirmed via Stripe.",
                            "Info"));
                        break;
                    }

                    case PaymentPurpose.LoanRepayment:
                    {
                        var loanQuery = db.LoanRecords.Where(l => l.UserId == userId && l.Status == LoanStatus.Active);
                        var loan = loanId.HasValue
                            ? await loanQuery.FirstOrDefaultAsync(l => l.Id == loanId.Value)
                            : await loanQuery.OrderBy(l => l.StartDate).FirstOrDefaultAsync();

                        if (loan != null)
                        {
                            var applied = Math.Min(amount, loan.OutstandingBalance);
                            var overpayment = amount - applied;

                            loan.OutstandingBalance -= applied;
                            user.CurrentDebt = Math.Max(0m, user.CurrentDebt - applied);

                            if (overpayment > 0m)
                            {
                                user.AvailableBalance += overpayment;
                            }

                            var fullyPaid = loan.OutstandingBalance <= 0m;
                            if (fullyPaid)
                            {
                                loan.Status = LoanStatus.PaidOff;
                                loan.PaidOffDate = DateTime.UtcNow;
                                loan.OutstandingBalance = 0m;
                                user.EthereumBalance += loan.CollateralEthAmount;
                            }

                            await userManager.UpdateAsync(user);

                            await ledger.AddTransactionAsync(
                                userId,
                                applied,
                                TransactionType.Debit,
                                $"Stripe Loan Repayment (Loan #{loan.Id}): ${applied:N2} | Ref: {externalId}",
                                categoryName: "Loan",
                                statusName: "Completed",
                                impactStatus: "Yes",
                                fallbackCategoryName: "Deposit");

                            var msg = fullyPaid
                                ? $"Loan #{loan.Id} fully repaid via Stripe! {loan.CollateralEthAmount:F4} ETH security collateral released."
                                : $"Stripe loan repayment of ${applied:N2} applied to Loan #{loan.Id}. Remaining: ${loan.OutstandingBalance:N2}.";

                            await outbox.PublishAsync("Notification", new NotificationPayload(userId, msg, "Success"));

                            if (!string.IsNullOrEmpty(user.Email))
                            {
                                await outbox.PublishAsync("Email:LoanRepaid", new LoanRepaidEmailPayload(
                                    user.Email, applied, fullyPaid, loan.OutstandingBalance));
                            }
                        }
                        else
                        {
                            // No active loan found — safely credit AvailableBalance so customer funds are never lost
                            user.AvailableBalance += amount;
                            await userManager.UpdateAsync(user);

                            await ledger.AddTransactionAsync(
                                userId,
                                amount,
                                TransactionType.Credit,
                                $"Stripe Payment Credited to Balance (No Active Loan) | Ref: {externalId}",
                                categoryName: "Deposit",
                                statusName: "Completed",
                                impactStatus: "No");
                        }
                        break;
                    }

                    case PaymentPurpose.FiatDeposit:
                    default:
                    {
                        user.AvailableBalance += amount;
                        await userManager.UpdateAsync(user);

                        await ledger.AddTransactionAsync(
                            userId,
                            amount,
                            TransactionType.Credit,
                            $"Stripe Deposit — Ref: {externalId}",
                            categoryName: "Deposit",
                            statusName: "Completed",
                            impactStatus: "No");

                        await outbox.PublishAsync("Notification", new NotificationPayload(
                            userId,
                            $"Your deposit of ${amount:N2} has been received and credited to your account.",
                            "Success"));

                        if (!string.IsNullOrEmpty(user.Email))
                        {
                            await outbox.PublishAsync("Email:DepositConfirmed", new DepositConfirmedEmailPayload(user.Email, amount));
                        }
                        break;
                    }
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
