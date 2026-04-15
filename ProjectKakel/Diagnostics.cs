using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ProjectKakel
{
    public class Diagnostics
    {
        public static async Task RunDiagnostics(string[] args)
        {
            var services = new ServiceCollection();
            var configuration = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json")
                .Build();

            services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Trace));
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            services.AddHttpClient();
            services.AddDistributedMemoryCache();
            services.AddScoped<IPriceOracleService, RealPriceOracleService>();
            services.AddScoped<IRiskAnalyticsService, RiskAnalyticsService>();
            services.AddScoped<IDashboardService, DashboardService>();

            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var dashboardService = scope.ServiceProvider.GetRequiredService<IDashboardService>();

            Console.WriteLine("Diagnostics started...");
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@projectkakel.com");
            if (user == null)
            {
                Console.WriteLine("User not found!");
                return;
            }

            Console.WriteLine($"Testing Dashboard for user: {user.Email}");
            try
            {
                var vm = await dashboardService.GetDashboardViewModelAsync(user);
                Console.WriteLine("Dashboard VM retrieved successfully!");
                Console.WriteLine($"Total Portfolio: {vm.TotalPortfolio}");
                Console.WriteLine($"Risk Rating: {vm.RiskProfile?.RiskRating}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"FATAL ERROR: {ex}");
            }
            Console.WriteLine("Diagnostics complete.");
        }
    }
}
