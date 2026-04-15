using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ProjectKakel.Tests.Integration;

public class InfrastructureTests : IntegrationTestBase
{
    public InfrastructureTests(WebApplicationFactory<Program> factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/openapi/v1.json")]
    public async Task Get_InfrastructureEndpoints_ReturnsSuccess(string url)
    {
        // Act
        var response = await Client.GetAsync(url);

        // Assert
        response.EnsureSuccessStatusCode(); 
    }

    [Fact]
    public async Task Get_Home_ReturnsSecurityHeaders()
    {
        // Act
        var response = await Client.GetAsync("/");

        // Assert
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.Contains("X-Frame-Options"));
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").First());
    }
}
