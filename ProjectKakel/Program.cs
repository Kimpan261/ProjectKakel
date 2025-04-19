using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Services;
using ProjectKakel.Models;
using ProjectKakel.Service;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace ProjectKakel
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Remove JWT — Use Identity cookie-based authentication only
            builder.Services.AddAuthentication(); // No schemes needed since Identity sets cookies by default
            builder.Services.AddAuthorization();

            // Database and Identity setup
            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            // App services
            builder.Services.AddTransient<IEmailSender, EmailSender>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<IStoredProcedureService, StoredProcedureService>();
            builder.Services.AddScoped<TokenService>();

            builder.Services.AddMemoryCache();
            builder.Services.AddHealthChecks();

            builder.Services.AddControllers(); // API controllers
            builder.Services.AddControllersWithViews(); // MVC + Razor Pages

            var app = builder.Build();

            // Database seeding
            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                var logger = services.GetRequiredService<ILogger<Program>>();
                try
                {
                    await DatabaseSeeder.SeedDatabase(services);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "An error occurred while seeding the database.");
                }
            }

            // Middleware pipeline
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication(); // Identity cookie middleware
            app.UseAuthorization();

            app.MapHealthChecks("/health");
            app.MapControllers();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");
            app.MapRazorPages();

            await app.RunAsync();
        }
    }
}
