using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Tests.Services
{
    public class TransactionLedgerServiceTests : IDisposable
    {
        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;
        private readonly TransactionLedgerService _service;

        public TransactionLedgerServiceTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            _db = new ApplicationDbContext(options);
            _cache = new MemoryCache(new MemoryCacheOptions());
            _service = new TransactionLedgerService(_db, _cache);

            _db.TransactionCategories.AddRange(
                new TransactionCategory { Id = 1, CategoryName = "Deposit" },
                new TransactionCategory { Id = 2, CategoryName = "Investment" },
                new TransactionCategory { Id = 3, CategoryName = "Swap" });
            _db.TransactionStatuses.AddRange(
                new TransactionStatus { Id = 1, StatusName = "Pending" },
                new TransactionStatus { Id = 2, StatusName = "Completed" });
            _db.AssetImpacts.AddRange(
                new AssetImpact { Id = 1, ImpactStatus = "Yes" },
                new AssetImpact { Id = 2, ImpactStatus = "No" });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            _cache.Dispose();
        }

        [Fact]
        public async Task AddTransactionAsync_ResolvesLookupsAndCachesThem()
        {
            var tx = await _service.AddTransactionAsync(
                "user-1", 150m, TransactionType.Credit, "Test Deposit",
                categoryName: "Deposit", statusName: "Completed", impactStatus: "No");

            await _db.SaveChangesAsync();

            Assert.Equal(1, tx.TransactionCategoryId);
            Assert.Equal(2, tx.TransactionStatusId);
            Assert.Equal(2, tx.IsAssetImpactingId);
            Assert.Single(_db.Transactions);
        }

        [Fact]
        public async Task AddTransactionAsync_UsesFallbackCategoryWhenPrimaryMissing()
        {
            var tx = await _service.AddTransactionAsync(
                "user-1", 500m, TransactionType.Credit, "Loan Disbursement",
                categoryName: "Loan", statusName: "Pending", impactStatus: "Yes",
                fallbackCategoryName: "Deposit");

            Assert.Equal(1, tx.TransactionCategoryId);
            Assert.Equal(1, tx.TransactionStatusId);
            Assert.Equal(1, tx.IsAssetImpactingId);
        }
    }

    public class EarnServiceTests : IDisposable
    {
        private readonly ApplicationDbContext _db;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly IMemoryCache _cache;
        private readonly EarnService _service;

        public EarnServiceTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            _db = new ApplicationDbContext(options);
            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
                .ReturnsAsync(IdentityResult.Success);

            _cache = new MemoryCache(new MemoryCacheOptions());
            var ledger = new TransactionLedgerService(_db, _cache);
            _service = new EarnService(_db, _userManagerMock.Object, ledger);

            _db.TransactionCategories.AddRange(
                new TransactionCategory { Id = 1, CategoryName = "Deposit" },
                new TransactionCategory { Id = 2, CategoryName = "Investment" });
            _db.TransactionStatuses.Add(new TransactionStatus { Id = 1, StatusName = "Completed" });
            _db.AssetImpacts.AddRange(
                new AssetImpact { Id = 1, ImpactStatus = "Yes" },
                new AssetImpact { Id = 2, ImpactStatus = "No" });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            _cache.Dispose();
        }

        [Fact]
        public async Task DepositAsync_PositiveAmount_UpdatesBalanceAndRecordsTransaction()
        {
            var user = new ApplicationUser { Id = "u1", AvailableBalance = 100m };

            var result = await _service.DepositAsync(user, 250m);

            Assert.True(result.Succeeded);
            Assert.Equal(350m, user.AvailableBalance);
            Assert.Single(_db.Transactions);
            Assert.Single(_db.Notifications);
        }

        [Fact]
        public async Task DepositAsync_NonPositiveAmount_ReturnsFailure()
        {
            var user = new ApplicationUser { Id = "u1", AvailableBalance = 100m };

            var result = await _service.DepositAsync(user, 0m);

            Assert.False(result.Succeeded);
            Assert.Equal(100m, user.AvailableBalance);
            Assert.Empty(_db.Transactions);
        }

        [Fact]
        public async Task StakeFiatAsync_InsufficientFunds_ReturnsFailure()
        {
            var user = new ApplicationUser { Id = "u1", AvailableBalance = 50m, InvestedBalance = 0m };

            var result = await _service.StakeFiatAsync(user, 100m);

            Assert.False(result.Succeeded);
            Assert.Equal(50m, user.AvailableBalance);
            Assert.Equal(0m, user.InvestedBalance);
        }

        [Fact]
        public async Task StakeEthAsync_RequiresRegulatoryTermsAcceptance()
        {
            var user = new ApplicationUser { Id = "u1", EthereumBalance = 2m, RegulatoryTermsAcceptedAt = null };

            var blocked = await _service.StakeEthAsync(user, 0.5m);
            Assert.False(blocked.Succeeded);

            await _service.AcceptTermsAsync(user);
            var ok = await _service.StakeEthAsync(user, 0.5m);
            Assert.True(ok.Succeeded);
            Assert.Equal(1.5m, user.EthereumBalance);
            Assert.Equal(0.5m, user.StakedEthereum);
        }
    }

    public class LoanServiceTests : IDisposable
    {
        private readonly ApplicationDbContext _db;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly Mock<IPriceOracleService> _oracleMock;
        private readonly IMemoryCache _cache;
        private readonly LoanService _service;

        public LoanServiceTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            _db = new ApplicationDbContext(options);
            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
                .ReturnsAsync(IdentityResult.Success);

            _oracleMock = new Mock<IPriceOracleService>();
            _oracleMock.Setup(o => o.GetLatestEthPriceUsdAsync()).ReturnsAsync(2000m);

            _cache = new MemoryCache(new MemoryCacheOptions());
            var calc = new FinancialCalculationService();
            var ledger = new TransactionLedgerService(_db, _cache);
            var outbox = new OutboxService(_db);

            _service = new LoanService(_db, _userManagerMock.Object, calc, ledger, outbox, _oracleMock.Object);

            _db.TransactionCategories.Add(new TransactionCategory { Id = 1, CategoryName = "Deposit" });
            _db.TransactionStatuses.Add(new TransactionStatus { Id = 1, StatusName = "Pending" });
            _db.AssetImpacts.Add(new AssetImpact { Id = 1, ImpactStatus = "Yes" });
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
            _cache.Dispose();
        }

        [Fact]
        public async Task RequestLoanAsync_ValidLoan_LocksCollateralAndQueuesOutboxEmail()
        {
            var user = new ApplicationUser { Id = "u1", Email = "u1@test.com", EthereumBalance = 5m, AvailableBalance = 0m };
            var model = new BorrowViewModel
            {
                LoanRequestAmount = 1000m,
                LoanReason = "Test",
                HasAcceptedContract = true,
                Signature = "User One"
            };

            var result = await _service.RequestLoanAsync(user, model);

            Assert.True(result.Succeeded);
            Assert.Equal(4m, user.EthereumBalance); // 1000 / 2000 * 2 = 1 ETH locked
            Assert.Equal(1000m, user.AvailableBalance);
            Assert.Equal(1000m, user.CurrentDebt);
            Assert.Single(_db.LoanRecords);
            // Both Notification and Email:LoanApproved queued atomically in Outbox
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Notification");
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Email:LoanApproved");
            // Oracle fetched only once (no double fetch)
            _oracleMock.Verify(o => o.GetLatestEthPriceUsdAsync(), Times.Once);
        }

        [Fact]
        public async Task RepayLoanAsync_FullRepayment_UnlocksCollateralAndQueuesEmail()
        {
            var user = new ApplicationUser { Id = "u1", Email = "u1@test.com", EthereumBalance = 4m, AvailableBalance = 1500m, CurrentDebt = 1000m };
            var loan = new LoanRecord
            {
                UserId = "u1",
                Principal = 1000m,
                OutstandingBalance = 1000m,
                CollateralEthAmount = 1m,
                Status = LoanStatus.Active
            };
            _db.LoanRecords.Add(loan);
            await _db.SaveChangesAsync();

            var result = await _service.RepayLoanAsync(user, loan.Id, 1000m);

            Assert.True(result.Succeeded);
            Assert.Equal(LoanStatus.PaidOff, loan.Status);
            Assert.Equal(5m, user.EthereumBalance);
            Assert.Equal(0m, user.CurrentDebt);
            Assert.Equal(500m, user.AvailableBalance);
            Assert.Contains(_db.OutboxMessages, m => m.Type == "Email:LoanRepaid");
        }
    }

    public class SwapVaultAndNexoServiceTests : IDisposable
    {
        private readonly ApplicationDbContext _db;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly IMemoryCache _cache;

        public SwapVaultAndNexoServiceTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            _db = new ApplicationDbContext(options);
            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            _userManagerMock.Setup(m => m.UpdateAsync(It.IsAny<ApplicationUser>()))
                .ReturnsAsync(IdentityResult.Success);
            _cache = new MemoryCache(new MemoryCacheOptions());
        }

        public void Dispose()
        {
            _db.Dispose();
            _cache.Dispose();
        }

        [Fact]
        public async Task VaultService_StakeAndUnstake_PersistsOutboxNotifications()
        {
            var outbox = new OutboxService(_db);
            var vault = new VaultService(_db, _userManagerMock.Object, outbox);
            var user = new ApplicationUser { Id = "u1", AvailableBalance = 200m, StakedVaultBalance = 0m };

            var stakeRes = await vault.StakeAsync(user, 75m);
            Assert.True(stakeRes.Succeeded);
            Assert.Equal(125m, user.AvailableBalance);
            Assert.Equal(75m, user.StakedVaultBalance);
            Assert.Equal(1, await _db.OutboxMessages.CountAsync());

            var unstakeRes = await vault.UnstakeAsync(user, 25m);
            Assert.True(unstakeRes.Succeeded);
            Assert.Equal(150m, user.AvailableBalance);
            Assert.Equal(50m, user.StakedVaultBalance);
            Assert.Equal(2, await _db.OutboxMessages.CountAsync());
        }

        [Fact]
        public async Task NexoTradeService_ImportCsvStream_DeduplicatesInSingleBatch()
        {
            var nexo = new NexoTradeService(_db);
            var csv = string.Join("\n",
                "Id,Timestamp,Symbol,Type,Price,Qty,Amount,Fee,Asset,Side,DealId",
                "tx-1,1700000000000,ETHUSDT,REALIZED_PNL,2000,1,42.50,0,USDT,long,d1",
                "tx-2,1700000060000,ETHUSDT,FUNDING_FEE,2000,1,-1.25,0,USDT,long,d1",
                "tx-1,1700000000000,ETHUSDT,REALIZED_PNL,2000,1,42.50,0,USDT,long,d1");

            using var ms1 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
            var count1 = await nexo.ImportCsvStreamAsync(ms1);
            Assert.Equal(2, count1);

            using var ms2 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
            var count2 = await nexo.ImportCsvStreamAsync(ms2);
            Assert.Equal(0, count2);

            var vm = await nexo.GetTradingDashboardAsync();
            Assert.Equal(42.50m, vm.TotalRealizedPnL);
            Assert.Equal(-1.25m, vm.TotalFundingCosts);
            Assert.Equal(100m, vm.WinRate);
        }
    }
}
