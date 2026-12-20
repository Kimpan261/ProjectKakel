using Hangfire;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using ProjectKakel.BackgroundJobs;
using ProjectKakel.Extensions;
using ProjectKakel.Hubs;
using ProjectKakel.Middlewares;
using Scalar.AspNetCore;

namespace ProjectKakel
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.AddObservabilityAndWeb();
            builder.Services.AddSecurityAndRateLimiting();
            builder.Services.AddDatabaseAndIdentity(builder.Configuration);
            builder.Services.AddApplicationServices(builder.Configuration);

            var app = builder.Build();

            await app.InitializeAndSeedDatabaseAsync();

            var forwardedHeadersOptions = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            };
            forwardedHeadersOptions.KnownNetworks.Clear();
            forwardedHeadersOptions.KnownProxies.Clear();
            app.UseForwardedHeaders(forwardedHeadersOptions);

            // Middleware Pipeline
            app.UseMiddleware<SecurityHeadersMiddleware>();
            app.UseMiddleware<GlobalExceptionMiddleware>();

            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");
            app.UseStaticFiles();
            app.UseRouting();

            app.UseRequestLocalization();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseOutputCache();
            app.UseRateLimiter();
            app.UseResponseCompression();

            app.UseHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = new[] { new HangfireAuthorizationFilter() }
            });

            try
            {
                ApplicationServicesExtensions.RegisterRecurringJobs();
            }
            catch (Exception ex)
            {
                app.Logger.LogError(ex, "Failed to register Hangfire recurring jobs during startup.");
            }

            app.MapHealthChecks("/health", new HealthCheckOptions
            {
                ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
            });

            if (app.Environment.IsDevelopment())
            {
                app.MapScalarApiReference();
            }

            app.MapOpenApi();
            app.MapControllers();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");
            app.MapRazorPages();
            app.MapHub<NotificationHub>("/notificationHub");

            await app.RunAsync();
        }
    }
}
