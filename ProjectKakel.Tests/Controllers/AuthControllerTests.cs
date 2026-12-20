using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using ProjectKakel.Controllers;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Xunit;

namespace ProjectKakel.Tests.Controllers
{
    public class AuthControllerTests
    {
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;
        private readonly TokenService _tokenService;
        private readonly AuthController _controller;

        public AuthControllerTests()
        {
            var store = new Mock<IUserStore<ApplicationUser>>();
            _userManagerMock = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);

            var configMock = new Mock<IConfiguration>();
            configMock.SetupGet(x => x["Jwt:Key"]).Returns("ThisIsAVerySecureKeyThatIsLongEnoughToWorkForHmacSha256_AuthTest");
            configMock.SetupGet(x => x["Jwt:Issuer"]).Returns("TestIssuer");
            configMock.SetupGet(x => x["Jwt:Audience"]).Returns("TestAudience");
            configMock.SetupGet(x => x["Jwt:ExpireMinutes"]).Returns("60");

            _tokenService = new TokenService(configMock.Object);
            _controller = new AuthController(_userManagerMock.Object, _tokenService);
        }

        [Fact]
        public async Task Login_ReturnsBadRequest_WhenModelIsInvalid()
        {
            // Arrange
            var model = new LoginApiModel { Email = null, Password = null };

            // Act
            var result = await _controller.Login(model);

            // Assert
            var objectResult = Assert.IsType<ObjectResult>(result);
            Assert.Equal(400, objectResult.StatusCode);
        }

        [Fact]
        public async Task Login_ReturnsUnauthorized_WhenUserNotFound()
        {
            // Arrange
            var model = new LoginApiModel { Email = "test@example.com", Password = "password" };
            _userManagerMock.Setup(u => u.FindByEmailAsync(model.Email)).ReturnsAsync((ApplicationUser)null!);

            // Act
            var result = await _controller.Login(model);

            // Assert
            var objectResult = Assert.IsType<ObjectResult>(result);
            Assert.Equal(401, objectResult.StatusCode);
        }

        [Fact]
        public async Task Login_ReturnsUnauthorized_WhenPasswordIsIncorrect()
        {
            // Arrange
            var model = new LoginApiModel { Email = "test@example.com", Password = "wrongpassword" };
            var user = new ApplicationUser { Email = model.Email, UserName = model.Email };

            _userManagerMock.Setup(u => u.FindByEmailAsync(model.Email)).ReturnsAsync(user);
            _userManagerMock.Setup(u => u.CheckPasswordAsync(user, model.Password)).ReturnsAsync(false);

            // Act
            var result = await _controller.Login(model);

            // Assert
            var objectResult = Assert.IsType<ObjectResult>(result);
            Assert.Equal(401, objectResult.StatusCode);
        }

        [Fact]
        public async Task Login_ReturnsOkWithTokens_WhenCredentialsAreValid()
        {
            // Arrange
            var model = new LoginApiModel { Email = "test@example.com", Password = "correctpassword" };
            var user = new ApplicationUser { Id = "123", Email = model.Email, UserName = model.Email };

            _userManagerMock.Setup(u => u.FindByEmailAsync(model.Email)).ReturnsAsync(user);
            _userManagerMock.Setup(u => u.CheckPasswordAsync(user, model.Password)).ReturnsAsync(true);
            _userManagerMock.Setup(u => u.UpdateAsync(user)).ReturnsAsync(IdentityResult.Success);

            // Act
            var result = await _controller.Login(model);

            // Assert
            var okResult = Assert.IsType<OkObjectResult>(result);
            var tokenResponse = Assert.IsType<TokenApiModel>(okResult.Value);

            Assert.NotNull(tokenResponse.AccessToken);
            Assert.NotNull(tokenResponse.RefreshToken);
        }
    }
}
