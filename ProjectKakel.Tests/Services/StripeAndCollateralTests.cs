using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Polly;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Tests.Services
{
    public class StripeAndCollateralTests : IDisposable
    {
        private const string WebhookSecret = "whsec_unit_test_secret_12345";
        private readonly ServiceProvider _sp;
        private readonly ApplicationDbContext _db;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly ApplicationUser _user;
        private readonly StripePaymentService _service;

        public StripeAndCollateralTests()
        {
            var services = new ServiceCollection();
            var dbName = Guid.NewGuid().ToString();

            services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(dbName));
            services.AddMemoryCache();

            _user = new ApplicationUser
            {
                Id = "user-pay-1",
                UserName = "payer@test.com",
                Email = "payer@test.com",
                AvailableBalance = 100m,
                EthereumBalance = 1.0m,
                EthereumCostBasisUsd = 2000m,
                CurrentDebt = 0m
            };

            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            _userManagerMock.Setup(m => m.FindByIdAsync(_user.Id)).ReturnsAsync(_user);
            _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);

            var oracleMock = new Mock<IPriceOracleService>();
            oracleMock.Setup(o => o.GetLatestEthPriceUsdAsync()).ReturnsAsync(2000m);

            services.AddSingleton(_userManagerMock.Object);
            services.AddSingleton(oracleMock.Object);
            services.AddSingleton<IFinancialCalculationService, FinancialCalculationService>();
            services.AddScoped<ITransactionLedgerService, TransactionLedgerService>();
            services.AddScoped<IOutboxService, OutboxService>();
            services.AddScoped<IIdempotencyService, IdempotencyService>();

            _sp = services.BuildServiceProvider();
            _db = _sp.GetRequiredService<ApplicationDbContext>();

            _db.TransactionCategories.AddRange(
                new TransactionCategory { Id = 1, CategoryName = "Deposit" },
                new TransactionCategory { Id = 2, CategoryName = "Investment" },
                new TransactionCategory { Id = 3, CategoryName = "Loan" });
            _db.TransactionStatuses.Add(new TransactionStatus { Id = 1, StatusName = "Completed" });
            _db.AssetImpacts.AddRange(
                new AssetImpact { Id = 1, ImpactStatus = "Yes" },
                new AssetImpact { Id = 2, ImpactStatus = "No" });
            _db.SaveChanges();

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Stripe:SecretKey"] = "sk_test_dummy",
                    ["Stripe:WebhookSecret"] = WebhookSecret
                })
                .Build();

            _service = new StripePaymentService(
                config,
                new Mock<ILogger<StripePaymentService>>().Object,
                _sp.GetRequiredService<IServiceScopeFactory>(),
                Policy.NoOpAsync());
        }

        public void Dispose() => _sp.Dispose();

        private static (string Json, string Signature) BuildSignedPaymentIntentEvent(
            string piId, long amountCents, string userId, PaymentPurpose purpose, int? loanId = null)
        {
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var loanMeta = loanId.HasValue ? $",\"loanId\":\"{loanId.Value}\"" : "";
            var json = $"{{\"id\":\"evt_{piId}\",\"object\":\"event\",\"api_version\":\"2026-02-25.clover\",\"created\":{ts},\"livemode\":false,\"pending_webhooks\":1,\"request\":{{\"id\":null,\"idempotency_key\":null}},\"type\":\"payment_intent.succeeded\",\"data\":{{\"object\":{{\"id\":\"{piId}\",\"object\":\"payment_intent\",\"amount\":{amountCents},\"amount_received\":{amountCents},\"currency\":\"usd\",\"status\":\"succeeded\",\"metadata\":{{\"userId\":\"{userId}\",\"amount\":\"{(amountCents / 100m).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}\",\"purpose\":\"{purpose}\"{loanMeta}}}}}}}}}";

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(WebhookSecret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{ts}.{json}"));
            var sig = $"t={ts},v1={Convert.ToHexString(hash).ToLowerInvariant()}";
            return (json, sig);
        }

        [Fact]
        public async Task DepositEthereumCollateral_CreditsEthAndRejectsDuplicateTxHash()
        {
            var txHash = "0xabcdef1234567890abcdef1234567890abcdef12";

            var first = await _service.DepositEthereumCollateralAsync(_user.Id, 0.5m, txHash, "0xSenderWallet");
            Assert.True(first.Succeeded);
            Assert.Equal(1.5m, _user.EthereumBalance);
            Assert.Equal(3000m, _user.EthereumCostBasisUsd); // +0.5 ETH * $2000

            var duplicate = await _service.DepositEthereumCollateralAsync(_user.Id, 0.5m, txHash, "0xSenderWallet");
            Assert.False(duplicate.Succeeded);
            Assert.Equal(1.5m, _user.EthereumBalance);
        }

        [Fact]
        public async Task Webhook_BuyEthereum_CreditsEthAtLivePrice()
        {
            var (json, sig) = BuildSignedPaymentIntentEvent("pi_buy_eth_1", 50000, _user.Id, PaymentPurpose.BuyEthereum);

            var ok = await _service.HandleWebhookAsync(json, sig);
            Assert.True(ok);
            Assert.Equal(1.25m, _user.EthereumBalance); // $500 / $2000 = 0.25 ETH
            Assert.Equal(2500m, _user.EthereumCostBasisUsd);
            Assert.Equal(100m, _user.AvailableBalance); // Fiat balance untouched
        }

        [Fact]
        public async Task Webhook_LendingFee_RecordsFeeWithoutCreditingSpendableBalance()
        {
            var (json, sig) = BuildSignedPaymentIntentEvent("pi_fee_1", 1500, _user.Id, PaymentPurpose.LendingFee);

            var ok = await _service.HandleWebhookAsync(json, sig);
            Assert.True(ok);
            Assert.Equal(100m, _user.AvailableBalance); // Platform revenue, not user credit
            Assert.Contains(_db.Transactions, t => t.Type == TransactionType.Debit && t.Amount == 15m);
        }

        [Fact]
        public async Task Webhook_LoanRepayment_PaysOffLoanAndReleasesCollateral()
        {
            _user.CurrentDebt = 200m;
            var loan = new LoanRecord
            {
                UserId = _user.Id,
                Principal = 200m,
                OutstandingBalance = 200m,
                CollateralEthAmount = 0.2m,
                Status = LoanStatus.Active
            };
            _db.LoanRecords.Add(loan);
            await _db.SaveChangesAsync();

            var (json, sig) = BuildSignedPaymentIntentEvent("pi_repay_1", 20000, _user.Id, PaymentPurpose.LoanRepayment, loan.Id);

            var ok = await _service.HandleWebhookAsync(json, sig);
            Assert.True(ok);
            await _db.Entry(loan).ReloadAsync();
            Assert.Equal(LoanStatus.PaidOff, loan.Status);
            Assert.Equal(0m, _user.CurrentDebt);
            Assert.Equal(1.2m, _user.EthereumBalance); // 1.0 + 0.2 ETH collateral released
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Email:LoanRepaid");
        }
    }
}
