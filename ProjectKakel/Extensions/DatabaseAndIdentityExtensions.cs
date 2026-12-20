using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Extensions
{
    public static class DatabaseAndIdentityExtensions
    {
        public static IServiceCollection AddDatabaseAndIdentity(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddScoped<Data.Interceptors.SlowQueryInterceptor>();
            services.AddDbContext<ApplicationDbContext>((sp, options) =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"))
                       .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                       .AddInterceptors(sp.GetRequiredService<Data.Interceptors.SlowQueryInterceptor>()));

            services.AddDefaultIdentity<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = configuration.GetValue<bool>("Identity:RequireConfirmedAccount", true);
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase = true;

                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            return services;
        }

        public static async Task InitializeAndSeedDatabaseAsync(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var services = scope.ServiceProvider;
            var logger = services.GetRequiredService<ILogger<Program>>();

            try
            {
                var connStr = app.Configuration.GetConnectionString("DefaultConnection");
                if (!string.IsNullOrWhiteSpace(connStr))
                {
                    var csb = new SqlConnectionStringBuilder(connStr);
                    logger.LogInformation("Database target: DataSource={DataSource}, InitialCatalog={Database}", csb.DataSource, csb.InitialCatalog);
                }

                var dbContext = services.GetRequiredService<ApplicationDbContext>();
                if (dbContext.Database.IsRelational())
                {
                    for (var attempt = 1; attempt <= 3; attempt++)
                    {
                        try
                        {
                            await dbContext.Database.MigrateAsync();
                            break;
                        }
                        catch (Exception ex) when (attempt < 3)
                        {
                            logger.LogWarning(ex, "Database migration attempt {Attempt}/3 failed (e.g. Azure SQL Serverless waking up); retrying in 5s...", attempt);
                            await Task.Delay(TimeSpan.FromSeconds(5));
                        }
                    }
                }
                else
                {
                    await dbContext.Database.EnsureCreatedAsync();
                }
                await DatabaseSeeder.SeedDatabase(services);

                var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
                var adminUser = await userManager.FindByEmailAsync("admin@projectkakel.com");
                if (adminUser != null && !await userManager.IsInRoleAsync(adminUser, "Admin"))
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                    logger.LogInformation("Ensured Admin role for {Email}", adminUser.Email);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while initializing or seeding the database.");
            }
        }
    }
}
