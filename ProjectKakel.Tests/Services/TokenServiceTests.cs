using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Moq;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Xunit;

namespace ProjectKakel.Tests.Services
{
    public class TokenServiceTests
    {
        private readonly TokenService _tokenService;
        private readonly Mock<IConfiguration> _configMock;

        public TokenServiceTests()
        {
            _configMock = new Mock<IConfiguration>();
            
            // Setup mock config for Token keys required by TokenService
            _configMock.SetupGet(x => x["Jwt:Key"]).Returns("ThisIsAVerySecureKeyThatIsLongEnoughToWorkForHmacSha256");
            _configMock.SetupGet(x => x["Jwt:Issuer"]).Returns("TestIssuer");
            _configMock.SetupGet(x => x["Jwt:Audience"]).Returns("TestAudience");

            _tokenService = new TokenService(_configMock.Object);
        }

        [Fact]
        public void GenerateToken_ReturnsValidJwtString()
        {
            // Arrange
            var user = new ApplicationUser { Email = "testuser@example.com", UserName = "testuser@example.com" };

            // Act
            var tokenString = _tokenService.GenerateToken(user);
            var tokenHandler = new JwtSecurityTokenHandler();

            // Assert
            Assert.False(string.IsNullOrWhiteSpace(tokenString));
            Assert.True(tokenHandler.CanReadToken(tokenString));
            
            var jwtToken = tokenHandler.ReadJwtToken(tokenString);
            Assert.Contains(jwtToken.Claims, c => c.Type == JwtRegisteredClaimNames.Sub && c.Value == "testuser@example.com");
        }

        [Fact]
        public void GenerateRefreshToken_ReturnsBase64StringOfCorrectLength()
        {
            // Act
            var refreshToken = _tokenService.GenerateRefreshToken();

            // Assert
            Assert.False(string.IsNullOrWhiteSpace(refreshToken));
            
            // 64 random bytes encoded as Base64 usually results in 88 characters
            Assert.Equal(88, refreshToken.Length);
            
            // Ensure no spaces or obviously invalid chars
            Assert.DoesNotContain(" ", refreshToken);
        }
    }
}
