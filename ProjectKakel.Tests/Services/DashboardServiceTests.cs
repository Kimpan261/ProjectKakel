using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Moq;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Xunit;

namespace ProjectKakel.Tests.Services
{
    public class DashboardServiceTests : IDisposable
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly Mock<IDistributedCache> _cacheMock;
        private readonly Mock<IPriceOracleService> _oracleMock;
        private readonly Mock<IRiskAnalyticsService> _riskMock;
        private readonly Mock<ILogger<DashboardService>> _loggerMock;
        private readonly DashboardService _dashboardService;

        public DashboardServiceTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString()) // Unique DB per instance
                .Options;

            _dbContext = new ApplicationDbContext(options);
            _cacheMock = new Mock<IDistributedCache>();
            _oracleMock = new Mock<IPriceOracleService>();
            _riskMock = new Mock<IRiskAnalyticsService>();
            _loggerMock = new Mock<ILogger<DashboardService>>();

            _dashboardService = new DashboardService(
                _dbContext, 
                _oracleMock.Object, 
                _riskMock.Object, 
                _cacheMock.Object, 
                _loggerMock.Object);
        }

        public void Dispose()
        {
            _dbContext.Database.EnsureDeleted();
            _dbContext.Dispose();
        }

        [Fact]
        public async Task GetGraphDataAsync_ReturnsFromCache_WhenDataExistsInCache()
        {
            // Arrange
            var expectedData = new List<GraphDataDto>
            {
                new GraphDataDto { Category = "Food", TotalAmount = 50.0m }
            };
            var serializedData = JsonSerializer.Serialize((IEnumerable<GraphDataDto>)expectedData);
            var cacheBytes = Encoding.UTF8.GetBytes(serializedData);

            // Mock GetAsync to return the byte array
            _cacheMock.Setup(c => c.GetAsync("DashboardGraphData", It.IsAny<CancellationToken>()))
                      .ReturnsAsync(cacheBytes);

            // Act
            var result = await _dashboardService.GetGraphDataAsync();

            // Assert
            Assert.NotNull(result);
            Assert.Single(result);
            Assert.Equal("Food", result.First().Category);
        }

        [Fact]
        public async Task GetGraphDataAsync_FetchesFromDbAndCaches_WhenCacheIsEmpty()
        {
            // Arrange
            var category = new TransactionCategory { Id = 1, CategoryName = "Groceries" };
            var transaction = new Transactions { 
                Id = 1, 
                Amount = 100.50m, 
                TransactionCategory = category, 
                TransactionCategoryId = 1, 
                UserId = "testuser", 
                TransactionStatusId = 1, 
                IsAssetImpactingId = 1,
                Date = DateTime.UtcNow
            };
            
            _dbContext.TransactionCategories.Add(category);
            _dbContext.Transactions.Add(transaction);
            await _dbContext.SaveChangesAsync();

            // Mock GetAsync to return null (cache miss)
            _cacheMock.Setup(c => c.GetAsync("DashboardGraphData", It.IsAny<CancellationToken>()))
                      .ReturnsAsync((byte[])null!);

            // Act
            var result = await _dashboardService.GetGraphDataAsync();

            // Assert
            Assert.NotNull(result);
            Assert.Single(result);
            Assert.Equal("Groceries", result.First().Category);
            Assert.Equal(100.50m, result.First().TotalAmount);

            // Verify SetAsync was called to cache the new db data
            _cacheMock.Verify(
                c => c.SetAsync("DashboardGraphData", It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task CreateUserAsync_ShouldAddUser()
        {
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };

            var result = await _dashboardService.CreateUserAsync(user);

            Assert.NotNull(result);
            Assert.Equal("testuser", result.UserName);
            Assert.Equal(1, await _dbContext.Users.CountAsync());
        }

        [Fact]
        public async Task GetDetailsAsync_ShouldReturnUser()
        {
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync();

            var result = await _dashboardService.GetDetailsAsync(user.Id);

            Assert.NotNull(result);
            Assert.Equal("testuser", result.UserName);
        }

        [Fact]
        public async Task UpdateUserAsync_ShouldModifyUser()
        {
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync();

            user.UserName = "updateduser";
            var result = await _dashboardService.UpdateUserAsync(user);

            Assert.NotNull(result);
            Assert.Equal("updateduser", result.UserName);
        }

        [Fact]
        public async Task DeleteUserAsync_ShouldRemoveUser()
        {
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            _dbContext.Users.Add(user);
            await _dbContext.SaveChangesAsync();

            var deleteResult = await _dashboardService.DeleteUserAsync(user.Id);

            Assert.True(deleteResult);
            Assert.Equal(0, await _dbContext.Users.CountAsync());
        }
    }
}
