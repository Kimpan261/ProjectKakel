using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Threading.Tasks;
using Moq;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace TestProjectKakel
{
    /// <summary>
    /// Unit tests for CRUD operations in DashboardService.
    /// </summary>
    [TestClass]
    public class DashboardServiceTests
    {
        private Mock<IPriceOracleService> _oracleMock = null!;
        private Mock<IRiskAnalyticsService> _riskMock = null!;
        private Mock<IDistributedCache> _cacheMock = null!;
        private Mock<ILogger<DashboardService>> _loggerMock = null!;

        /// <summary>
        /// Clears the database by deleting and recreating it before each test.
        /// This ensures each test starts with an empty database.
        /// </summary>
        [TestInitialize]
        public async Task TestInitialize()
        {
            using var context = GetInMemoryDbContext();
            await context.Database.EnsureDeletedAsync(); // Deletes the in-memory database if it exists
            await context.Database.EnsureCreatedAsync(); // Recreates the in-memory database
            
            _oracleMock = new Mock<IPriceOracleService>();
            _riskMock = new Mock<IRiskAnalyticsService>();
            _cacheMock = new Mock<IDistributedCache>();
            _loggerMock = new Mock<ILogger<DashboardService>>();
        }

        /// <summary>
        /// Sets up an in-memory database context for testing.
        /// </summary>
        private ApplicationDbContext GetInMemoryDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: "TestDatabase")
                .Options;
            return new ApplicationDbContext(options);
        }

        /// <summary>
        /// Creates a new instance of DashboardService using the in-memory database context.
        /// </summary>
        private DashboardService GetDashboardService(ApplicationDbContext context)
        {
            return new DashboardService(context, _oracleMock.Object, _riskMock.Object, _cacheMock.Object, _loggerMock.Object);
        }

        /// <summary>
        /// Tests adding a new user to the database.
        /// </summary>
        [TestMethod]
        public async Task CreateUserAsync_ShouldAddUser()
        {
            using var context = GetInMemoryDbContext();
            var service = GetDashboardService(context);

            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };

            // Act: Call CreateUserAsync to add a new user
            var result = await service.CreateUserAsync(user);

            // Assert: Verify the user was added correctly
            Assert.IsNotNull(result);
            Assert.AreEqual("testuser", result.UserName);
            Assert.AreEqual(1, await context.Users.CountAsync()); // Confirm only one user was added
        }

        /// <summary>
        /// Tests retrieving a user's details by their ID.
        /// </summary>
        [TestMethod]
        public async Task GetDetailsAsync_ShouldReturnUser()
        {
            using var context = GetInMemoryDbContext();
            var service = GetDashboardService(context);

            // Arrange: Add a user to the in-memory database
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            context.Users.Add(user);
            await context.SaveChangesAsync();

            // Act: Retrieve user details
            var result = await service.GetDetailsAsync(user.Id);

            // Assert: Confirm correct user details were retrieved
            Assert.IsNotNull(result);
            Assert.AreEqual("testuser", result.UserName);
        }

        /// <summary>
        /// Tests modifying an existing user's details.
        /// </summary>
        [TestMethod]
        public async Task UpdateUserAsync_ShouldModifyUser()
        {
            using var context = GetInMemoryDbContext();
            var service = GetDashboardService(context);

            // Arrange: Add a user to the database
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            context.Users.Add(user);
            await context.SaveChangesAsync();

            // Act: Update the user's UserName
            user.UserName = "updateduser";
            var result = await service.UpdateUserAsync(user);

            // Assert: Verify that the user's details were updated
            Assert.IsNotNull(result);
            Assert.AreEqual("updateduser", result.UserName);
        }

        /// <summary>
        /// Tests deleting a user from the database by their ID.
        /// </summary>
        [TestMethod]
        public async Task DeleteUserAsync_ShouldRemoveUser()
        {
            using var context = GetInMemoryDbContext();
            var service = GetDashboardService(context);

            // Arrange: Add a user to the database
            var user = new ApplicationUser { UserName = "testuser", Email = "testuser@example.com" };
            context.Users.Add(user);
            await context.SaveChangesAsync();

            // Act: Delete the user by ID
            var deleteResult = await service.DeleteUserAsync(user.Id);

            // Assert: Confirm the user was removed successfully
            Assert.IsTrue(deleteResult);
            Assert.AreEqual(0, await context.Users.CountAsync());
        }
    }
}
