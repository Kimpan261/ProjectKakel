using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Tests.Services
{
    public class WithdrawalAndEthereumTests : IDisposable
    {
        private readonly ApplicationDbContext _db;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly Mock<IPriceOracleService> _oracleMock;
        private readonly WithdrawalService _withdrawalService;

        public WithdrawalAndEthereumTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            _db = new ApplicationDbContext(options);

            _db.TransactionCategories.AddRange(
                new TransactionCategory { Id = 1, CategoryName = "Withdrawal" },
                new TransactionCategory { Id = 2, CategoryName = "Deposit" },
                new TransactionCategory { Id = 3, CategoryName = "Investment" });
            _db.TransactionStatuses.AddRange(
                new TransactionStatus { Id = 1, StatusName = "Pending" },
                new TransactionStatus { Id = 2, StatusName = "Completed" });
            _db.AssetImpacts.AddRange(
                new AssetImpact { Id = 1, ImpactStatus = "Yes" },
                new AssetImpact { Id = 2, ImpactStatus = "No" });
            _db.SaveChanges();

            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(
                store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
                .ReturnsAsync(IdentityResult.Success);

            _oracleMock = new Mock<IPriceOracleService>();
            _oracleMock.Setup(o => o.GetLatestEthPriceUsdAsync()).ReturnsAsync(2000m);

            var ledger = new TransactionLedgerService(_db, new MemoryCache(new MemoryCacheOptions()));
            var outbox = new OutboxService(_db);
            var calc = new FinancialCalculationService();
            var payoutMock = new Mock<IPayoutProviderService>();
            payoutMock.Setup(p => p.BroadcastEthWithdrawalAsync(It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<string>()))
                .ReturnsAsync(new PayoutResult(true, "0xsandbox_test_tx_hash", "Sandbox", "Sandbox ETH broadcast"));

            _withdrawalService = new WithdrawalService(
                _db, _userManagerMock.Object, ledger, outbox, _oracleMock.Object, calc, payoutMock.Object);
        }

        public void Dispose() => _db.Dispose();

        private static ApplicationUser CreateUser(
            bool verified = true,
            decimal availableBalance = 1000m,
            decimal ethBalance = 2.0m,
            decimal ethCostBasis = 4000m,
            decimal currentDebt = 0m) => new()
            {
                Id = "user-w-1",
                UserName = "withdrawer@test.com",
                Email = "withdrawer@test.com",
                IdentityVerified = verified,
                AvailableBalance = availableBalance,
                EthereumBalance = ethBalance,
                EthereumCostBasisUsd = ethCostBasis,
                CurrentDebt = currentDebt
            };

        [Fact]
        public async Task RequestFiatWithdrawal_BlocksUnverifiedUser()
        {
            var user = CreateUser(verified: false, availableBalance: 500m);

            var result = await _withdrawalService.RequestFiatWithdrawalAsync(user, 100m, "SE4550000000058398257466");

            Assert.False(result.Succeeded);
            Assert.Contains("KYC", result.Message);
            Assert.Equal(500m, user.AvailableBalance);
            Assert.Empty(_db.Transactions);
        }

        [Fact]
        public async Task RequestFiatWithdrawal_BlocksInsufficientBalance()
        {
            var user = CreateUser(verified: true, availableBalance: 50m);

            var result = await _withdrawalService.RequestFiatWithdrawalAsync(user, 100m, "SE4550000000058398257466");

            Assert.False(result.Succeeded);
            Assert.Contains("Insufficient", result.Message);
            Assert.Equal(50m, user.AvailableBalance);
        }

        [Fact]
        public async Task RequestFiatWithdrawal_EscrowsBalanceAndQueuesPendingTxAndOutbox()
        {
            var user = CreateUser(verified: true, availableBalance: 1000m);

            var result = await _withdrawalService.RequestFiatWithdrawalAsync(user, 250m, "SE4550000000058398257466");

            Assert.True(result.Succeeded);
            Assert.Equal(750m, user.AvailableBalance);

            var tx = Assert.Single(_db.Transactions);
            Assert.Equal(250m, tx.Amount);
            Assert.Equal(TransactionType.Debit, tx.Type);
            Assert.Equal(1, tx.TransactionStatusId); // Pending
            Assert.Contains("Fiat Withdrawal Request", tx.Description);

            Assert.Contains(_db.OutboxMessages, m => m.Type == "Notification");
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Email:WithdrawalRequested");
        }

        [Fact]
        public async Task WithdrawEthCollateral_RejectsInvalidEthAddress()
        {
            var user = CreateUser(verified: true, ethBalance: 2.0m);

            var result = await _withdrawalService.WithdrawEthCollateralAsync(user, 0.5m, "not-a-valid-eth-address");

            Assert.False(result.Succeeded);
            Assert.Contains("Ethereum wallet address", result.Message);
            Assert.Equal(2.0m, user.EthereumBalance);
        }

        [Fact]
        public async Task WithdrawEthCollateral_BlocksWhenRemainingEthCannotCoverActiveDebt()
        {
            // 2.0 ETH @ $2,000 = $4,000 -> max LTV (50%) = $2,000. Debt = $1,500 (needs >= 1.5 ETH).
            // Trying to withdraw 1.0 ETH leaves 1.0 ETH ($2,000 * 50% = $1,000 < $1,500 debt) -> must reject!
            var user = CreateUser(verified: true, ethBalance: 2.0m, ethCostBasis: 4000m, currentDebt: 1500m);

            var result = await _withdrawalService.WithdrawEthCollateralAsync(
                user, 1.0m, "0x742d35Cc6634C0532925a3b844Bc454e4438f44e");

            Assert.False(result.Succeeded);
            Assert.Contains("active debt", result.Message);
            Assert.Equal(2.0m, user.EthereumBalance);
        }

        [Fact]
        public async Task WithdrawEthCollateral_SucceedsWhenUnlockedEthCoversDebt()
        {
            // 2.0 ETH @ $2,000, Debt = $1,000 (needs 1.0 ETH). Withdrawing 0.5 ETH leaves 1.5 ETH (LTV $1,500 >= $1,000).
            var user = CreateUser(verified: true, ethBalance: 2.0m, ethCostBasis: 4000m, currentDebt: 1000m);

            var result = await _withdrawalService.WithdrawEthCollateralAsync(
                user, 0.5m, "0x742d35Cc6634C0532925a3b844Bc454e4438f44e");

            Assert.True(result.Succeeded);
            Assert.Equal(1.5m, user.EthereumBalance);
            Assert.Equal(3000m, user.EthereumCostBasisUsd); // 4000 - (0.5 * 2000)

            var tx = Assert.Single(_db.Transactions);
            Assert.Equal(1000m, tx.Amount);
            Assert.Equal(TransactionType.Debit, tx.Type);
            Assert.Contains("ETH Collateral Withdrawal", tx.Description);
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Notification");
        }

        [Theory]
        [InlineData("0xde0b6b3a7640000", 1.0)]
        [InlineData("0x6f05b59d3b20000", 0.5)]
        [InlineData("0x0", 0.0)]
        [InlineData(null, 0.0)]
        public void EthereumVerification_HexWeiToEth_ConvertsStandardValuesCorrectly(string? hexWei, double expected)
        {
            var actual = EthereumVerificationService.HexWeiToEth(hexWei);
            Assert.Equal((decimal)expected, actual);
        }

        [Fact]
        public async Task EthereumVerification_ConfirmedSepoliaTx_ReturnsVerifiedOnChain()
        {
            const string custody = "0x71C7656EC7ab88b098defB751B7401B5f6d8976F";
            const string sender = "0x1111111111111111111111111111111111111111";
            var handler = new StubRpcHandler(body =>
            {
                if (body.Contains("eth_getTransactionByHash"))
                {
                    return $"{{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{{\"from\":\"{sender}\",\"to\":\"{custody.ToLowerInvariant()}\",\"value\":\"0xde0b6b3a7640000\"}}}}";
                }
                return "{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"status\":\"0x1\"}}";
            });

            var svc = CreateEthVerifier(handler, strictMode: true);
            var res = await svc.VerifyDepositTransactionAsync("0x" + new string('a', 64), custody, 1.0m);

            Assert.True(res.IsVerifiedOnChain);
            Assert.False(res.Rejected);
            Assert.Equal(1.0m, res.ConfirmedEthAmount);
            Assert.Equal(sender, res.ConfirmedSender);
        }

        [Fact]
        public async Task EthereumVerification_WrongRecipient_ReturnsRejected()
        {
            const string custody = "0x71C7656EC7ab88b098defB751B7401B5f6d8976F";
            var handler = new StubRpcHandler(_ =>
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"from\":\"0x1111111111111111111111111111111111111111\",\"to\":\"0x9999999999999999999999999999999999999999\",\"value\":\"0xde0b6b3a7640000\"}}");

            var svc = CreateEthVerifier(handler, strictMode: false);
            var res = await svc.VerifyDepositTransactionAsync("0x" + new string('b', 64), custody, 0.5m);

            Assert.False(res.IsVerifiedOnChain);
            Assert.True(res.Rejected);
            Assert.Contains("does not match platform custody wallet", res.Message);
        }

        [Fact]
        public async Task EthereumVerification_MissingTx_RespectsStrictVsSandboxMode()
        {
            const string custody = "0x71C7656EC7ab88b098defB751B7401B5f6d8976F";
            var handler = new StubRpcHandler(_ => "{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":null}");

            var strictSvc = CreateEthVerifier(handler, strictMode: true);
            var strictRes = await strictSvc.VerifyDepositTransactionAsync("0x" + new string('c', 64), custody, 0.25m);
            Assert.True(strictRes.Rejected);
            Assert.False(strictRes.IsVerifiedOnChain);

            var sandboxSvc = CreateEthVerifier(handler, strictMode: false);
            var sandboxRes = await sandboxSvc.VerifyDepositTransactionAsync("0x" + new string('c', 64), custody, 0.25m);
            Assert.False(sandboxRes.Rejected);
            Assert.False(sandboxRes.IsVerifiedOnChain);
            Assert.Contains("Sandbox", sandboxRes.Message);
        }

        private static EthereumVerificationService CreateEthVerifier(HttpMessageHandler handler, bool strictMode)
        {
            var httpClient = new HttpClient(handler);
            var factoryMock = new Mock<IHttpClientFactory>();
            factoryMock.Setup(f => f.CreateClient("EthereumRpc")).Returns(httpClient);

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Crypto:EthereumRpcUrl"] = "https://sepolia.test.local",
                    ["Crypto:RequireOnChainVerification"] = strictMode.ToString()
                })
                .Build();

            return new EthereumVerificationService(
                factoryMock.Object,
                config,
                new Mock<ILogger<EthereumVerificationService>>().Object);
        }

        private sealed class StubRpcHandler : HttpMessageHandler
        {
            private readonly Func<string, string> _responder;

            public StubRpcHandler(Func<string, string> responder) => _responder = responder;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var body = request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : "";
                var json = _responder(body);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            }
        }
    }
}
