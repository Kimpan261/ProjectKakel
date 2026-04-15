using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Authorization;
using ProjectKakel.Data;
using ProjectKakel.Services;
using ProjectKakel.Services;
using ProjectKakel.Models;
using ProjectKakel.Filters;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using Serilog;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Hangfire;
using ProjectKakel.BackgroundJobs;
using ProjectKakel.Validators;
using FluentValidation;
using FluentValidation.AspNetCore;
using Asp.Versioning;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using HealthChecks.UI.Client;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Polly;
using Polly.Extensions.Http;

namespace ProjectKakel
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Host.UseSerilog((context, services, configuration) => configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter()));

            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
                options.AddPolicy("ResourceOwner", policy =>
                    policy.Requirements.Add(new ResourceOwnerRequirement()));
            });
            builder.Services.AddSingleton<IAuthorizationHandler, ResourceOwnerHandler>();
            builder.Services.AddProblemDetails();

            builder.Services.AddHsts(options =>
            {
                options.Preload = true;
                options.IncludeSubDomains = true;
                options.MaxAge = TimeSpan.FromDays(365);
            });

            // OpenTelemetry
            builder.Services.AddOpenTelemetry()
                .WithTracing(tracing => tracing
                    .AddSource("ProjectKakel")
                    .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("ProjectKakel"))
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddSqlClientInstrumentation(options => options.SetDbStatementForText = true)
                    // .AddConsoleExporter());
                    );

            // Database and Identity setup
            builder.Services.AddScoped<Data.Interceptors.SlowQueryInterceptor>();
            builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
                       .AddInterceptors(sp.GetRequiredService<Data.Interceptors.SlowQueryInterceptor>()));

            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
                // Security Audit: Enhanced password policy
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase = true;
                
                // Account lockout
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            // Rate Limiting
            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = 100,
                            Window = TimeSpan.FromMinutes(1)
                        }));

                options.AddFixedWindowLimiter("Auth", opt =>
                {
                    opt.PermitLimit = 5;
                    opt.Window = TimeSpan.FromMinutes(1);
                });

                options.AddFixedWindowLimiter("WebhookPolicy", opt =>
                {
                    opt.PermitLimit = 10;
                    opt.Window = TimeSpan.FromMinutes(1);
                });

                options.AddFixedWindowLimiter("Admin", opt =>
                {
                    opt.PermitLimit = 10;
                    opt.Window = TimeSpan.FromMinutes(1);
                });
            });

            builder.Services.AddResponseCompression(options =>
            {
                options.EnableForHttps = true;
                options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
                options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
            });

            // Hangfire
            builder.Services.AddHangfire(configuration => configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddHangfireServer();
            
            // --- Resilience Policies (Polly) ---
            var retryPolicy = Polly.Extensions.Http.HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
                
            var circuitBreakerPolicy = Polly.Extensions.Http.HttpPolicyExtensions
                .HandleTransientHttpError()
                .CircuitBreakerAsync(3, TimeSpan.FromSeconds(30));
            
            builder.Services.AddSingleton<Polly.IAsyncPolicy<HttpResponseMessage>>(retryPolicy);
            // Alternatively, register specifically for HttpClient
            builder.Services.AddHttpClient("ResilientClient")
                .AddPolicyHandler(retryPolicy)
                .AddPolicyHandler(circuitBreakerPolicy);

            var stripeRetryPolicy = Polly.Policy
                .Handle<Stripe.StripeException>()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
            builder.Services.AddSingleton<Polly.IAsyncPolicy>(stripeRetryPolicy);

            // Application Services
            builder.Services.AddTransient<IBackgroundJobsService, BackgroundJobsService>();
            builder.Services.AddTransient<IEmailSender, EmailSender>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<IStoredProcedureService, StoredProcedureService>();
            builder.Services.AddScoped<TokenService>();
            builder.Services.AddScoped<IRiskAnalyticsService, RiskAnalyticsService>();
            builder.Services.AddScoped<IOutboxService, OutboxService>();
            builder.Services.AddSingleton<IFinancialCalculationService, FinancialCalculationService>();
            builder.Services.AddScoped<OutboxProcessorJob>();
            builder.Services.AddScoped<IPaymentService, StripePaymentService>();
            builder.Services.AddScoped<AuditActionFilter>();
            builder.Services.AddScoped<IEmailNotificationService, EmailNotificationService>();
            builder.Services.AddScoped<INotificationService, NotificationService>();
            builder.Services.AddScoped<IDashboardService, DashboardService>();
            builder.Services.AddScoped<RealPriceOracleService>();
            builder.Services.AddScoped<IPriceOracleService>(sp => 
                new CachedPriceOracleService(
                    sp.GetRequiredService<RealPriceOracleService>(),
                    sp.GetRequiredService<IDistributedCache>(),
                    sp.GetRequiredService<ILogger<CachedPriceOracleService>>()
                ));
            builder.Services.AddScoped<LoanInterestAccrualJob>();
            builder.Services.AddScoped<LiquidationJob>();
            builder.Services.AddScoped<YieldDistributionJob>();
            builder.Services.AddScoped<LimitOrderJob>();
            builder.Services.AddScoped<ITwoFactorService, TwoFactorService>();
            builder.Services.AddScoped(typeof(Repositories.IRepository<>), typeof(Repositories.Repository<>));
            builder.Services.AddScoped<Repositories.IProjectRepository, Repositories.ProjectRepository>();

            // Caching
            var redisConnection = builder.Configuration.GetConnectionString("RedisConnection");
            if (!string.IsNullOrEmpty(redisConnection))
            {
                builder.Services.AddStackExchangeRedisCache(options => {
                    options.Configuration = redisConnection;
                    options.InstanceName = "ProjectKakel_";
                });
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
            }

            builder.Services.AddOutputCache(options =>
            {
                options.AddPolicy("PublicPages", b => 
                    b.Expire(TimeSpan.FromMinutes(5)).SetVaryByQuery("culture"));
            });

            builder.Services.AddHttpContextAccessor();

            builder.Services.AddHealthChecks()
                .AddCheck("Self", () => HealthCheckResult.Healthy())
                .AddSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")!, name: "sqlserver")
                .AddRedis(builder.Configuration.GetConnectionString("RedisConnection") ?? "localhost:6379", name: "redis")
                .AddHangfire(options => { options.MinimumAvailableServers = 1; }, name: "hangfire");
            builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

            builder.Services.AddControllersWithViews()
                .AddViewLocalization(LanguageViewLocationExpanderFormat.Suffix)
                .AddDataAnnotationsLocalization();

            builder.Services.AddMemoryCache();
            builder.Services.AddSingleton(provider => new AutoMapper.MapperConfiguration(cfg => {
                cfg.AddProfile<Mappings.AutoMapperProfile>();
            }).CreateMapper());

            builder.Services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new Asp.Versioning.ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            }).AddMvc();

            builder.Services.AddOpenApi("v1", options =>
            {
                // Optional: add customizations here
            });
            builder.Services.AddFluentValidationAutoValidation();
            builder.Services.AddValidatorsFromAssemblyContaining<LoginApiModelValidator>();
            builder.Services.AddSignalR();

            builder.Services.Configure<RequestLocalizationOptions>(options =>
            {
                var supportedCultures = new[] { new CultureInfo("en-US"), new CultureInfo("sv-SE") };
                options.DefaultRequestCulture = new RequestCulture("en-US");
                options.SupportedCultures = supportedCultures;
                options.SupportedUICultures = supportedCultures;
            });

            var app = builder.Build();

            // Database Seeding
            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;
                var logger = services.GetRequiredService<ILogger<Program>>();
                try
                {
                    await DatabaseSeeder.SeedDatabase(services);
                    
                    // Force admin role check
                    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
                    var adminUser = await userManager.FindByEmailAsync("admin@projectkakel.com");
                    if (adminUser != null)
                    {
                        if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
                        {
                            await userManager.AddToRoleAsync(adminUser, "Admin");
                            logger.LogCritical("FORCED Admin role for admin@projectkakel.com");
                        }
                        else
                        {
                            logger.LogCritical("admin@projectkakel.com IS ALREADY in Admin role.");
                        }
                        
                        var roles = await userManager.GetRolesAsync(adminUser);
                        logger.LogCritical("Current roles for Admin: {Roles}", string.Join(", ", roles));
                    }
                    else
                    {
                        logger.LogCritical("Admin user NOT FOUND during forced check!");
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "An error occurred while seeding the database.");
                }
            }

            // Middleware Pipeline
            app.UseMiddleware<Middlewares.SecurityHeadersMiddleware>();
            app.UseMiddleware<Middlewares.GlobalExceptionMiddleware>();
            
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
            // app.UseHttpsRedirection();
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

            // recurring jobs
            RecurringJob.AddOrUpdate<IBackgroundJobsService>("daily-auto-invest", service => service.ProcessAutoInvestmentsAsync(), Cron.Daily);
            RecurringJob.AddOrUpdate<OutboxProcessorJob>("outbox-processor", job => job.ProcessAsync(), "*/30 * * * * *");
            RecurringJob.AddOrUpdate<LoanInterestAccrualJob>("loan-interest-accrual", job => job.AccrueInterestAsync(), Cron.Daily);
            RecurringJob.AddOrUpdate<LimitOrderJob>("limit-order-processor", job => job.ProcessAsync(), "*/30 * * * * *");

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
            app.MapHub<ProjectKakel.Hubs.NotificationHub>("/notificationHub");

            await app.RunAsync();
        }
    }
}
