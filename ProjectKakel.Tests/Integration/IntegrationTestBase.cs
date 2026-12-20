using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProjectKakel;
using ProjectKakel.Data;
using ProjectKakel.Models;
using Hangfire;
using Hangfire.MemoryStorage;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace ProjectKakel.Tests.Integration;

/// <summary>
/// Base class for integration tests using in-memory database.
/// </summary>
public class IntegrationTestBase : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    protected readonly WebApplicationFactory<Program> Factory;
    protected readonly HttpClient Client;
    protected readonly IServiceScope Scope;
    protected readonly ApplicationDbContext Db;
    protected readonly UserManager<ApplicationUser> UserManager;

    public IntegrationTestBase(WebApplicationFactory<Program> factory)
    {
        Factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "IntegrationTestSecretKey_AtLeast32BytesLong!",
                    ["Jwt:Issuer"] = "ProjectKakelIssuer",
                    ["Jwt:Audience"] = "ProjectKakelAudience",
                    ["Jwt:ExpireMinutes"] = "60"
                });
            });
            builder.ConfigureServices(services =>
            {
                // Remove existing DB and Hangfire services (including Hangfire IHostedService)
                var toRemove = services.Where(d =>
                    d.ServiceType == typeof(DbContextOptions<ApplicationDbContext>) ||
                    d.ServiceType == typeof(ApplicationDbContext) ||
                    (d.ServiceType.Namespace != null && d.ServiceType.Namespace.StartsWith("Hangfire")) ||
                    (d.ImplementationType?.Namespace != null && d.ImplementationType.Namespace.StartsWith("Hangfire"))).ToList();

                foreach (var d in toRemove) services.Remove(d);

                // Remove all production health check registrations (SQL Server, Hangfire, Redis)
                var healthCheckServices = services.Where(d =>
                    d.ServiceType == typeof(HealthCheckService) ||
                    d.ServiceType == typeof(IConfigureOptions<HealthCheckServiceOptions>) ||
                    d.ServiceType == typeof(IPostConfigureOptions<HealthCheckServiceOptions>) ||
                    d.ServiceType.Name.Contains("HealthCheck")).ToList();
                foreach (var d in healthCheckServices) services.Remove(d);

                // Re-add In-Memory DB
                services.AddDbContext<ApplicationDbContext>(options =>
                {
                    options.UseInMemoryDatabase("IntegrationTestDb_" + Guid.NewGuid());
                    options.UseInternalServiceProvider(new ServiceCollection()
                        .AddEntityFrameworkInMemoryDatabase()
                        .BuildServiceProvider());
                });

                // Re-add Hangfire in memory
                services.AddHangfire(config => config.UseMemoryStorage());

                // Add simple in-memory health check
                services.AddHealthChecks().AddCheck("Test", () => HealthCheckResult.Healthy());
            });
        });

        Client = Factory.CreateClient();
        Scope = Factory.Services.CreateScope();
        Db = Scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        UserManager = Scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // Ensure DB is created
        Db.Database.EnsureCreated();
    }

    protected async Task<ApplicationUser> CreateTestUser(string email = "test@projectkakel.com", decimal balance = 1000m)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AvailableBalance = balance,
            EthereumBalance = 10m,
            AMLPassed = true,
            KycStatus = KycStatus.Approved,
            IdentityVerified = true
        };
        await UserManager.CreateAsync(user, "Test!Password123");
        return user;
    }

    public void Dispose()
    {
        Scope.Dispose();
        Client.Dispose();
    }
}
