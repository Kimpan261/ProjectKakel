using Hangfire;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Polly;
using Polly.Extensions.Http;
using ProjectKakel.BackgroundJobs;
using ProjectKakel.Filters;
using ProjectKakel.Repositories;
using ProjectKakel.Services;

namespace ProjectKakel.Extensions
{
    public static class ApplicationServicesExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
        {
            var defaultConnection = configuration.GetConnectionString("DefaultConnection")!;

            // Hangfire
            services.AddHangfire(cfg => cfg
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(defaultConnection));
            services.AddHangfireServer();

            // Resilience Policies (Polly)
            var retryPolicy = HttpPolicyExtensions
                .HandleTransientHttpError()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

            var circuitBreakerPolicy = HttpPolicyExtensions
                .HandleTransientHttpError()
                .CircuitBreakerAsync(3, TimeSpan.FromSeconds(30));

            services.AddSingleton<IAsyncPolicy<HttpResponseMessage>>(retryPolicy);
            services.AddHttpClient("ResilientClient")
                .AddPolicyHandler(retryPolicy)
                .AddPolicyHandler(circuitBreakerPolicy);

            services.AddHttpClient("PriceOracle", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(5);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("BlockLend/1.0");
                client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            });

            services.AddHttpClient("EthereumRpc", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(8);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("BlockLend/1.0");
            });

            services.AddHttpClient("CustodySigner", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("BlockLend/1.0");
            });

            services.AddHttpClient("Resend", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("BlockLend/1.0");
            });

            var stripeRetryPolicy = Policy
                .Handle<Stripe.StripeException>()
                .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
            services.AddSingleton<IAsyncPolicy>(stripeRetryPolicy);

            // Core Services
            services.AddTransient<IBackgroundJobsService, BackgroundJobsService>();
            services.AddTransient<IEmailSender, EmailSender>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<TokenService>();
            services.AddScoped<IRiskAnalyticsService, RiskAnalyticsService>();
            services.AddScoped<IOutboxService, OutboxService>();
            services.AddSingleton<IFinancialCalculationService, FinancialCalculationService>();
            services.AddScoped<IPaymentService, StripePaymentService>();
            services.AddScoped<AuditActionFilter>();
            services.AddScoped<IdempotencyActionFilter>();
            services.AddScoped<IEmailNotificationService, EmailNotificationService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<ITwoFactorService, TwoFactorService>();
            services.AddScoped<IIdempotencyService, IdempotencyService>();
            services.AddScoped<ITransactionLedgerService, TransactionLedgerService>();
            services.AddScoped<IEarnService, EarnService>();
            services.AddScoped<ILoanService, LoanService>();
            services.AddScoped<ISwapService, SwapService>();
            services.AddScoped<IVaultService, VaultService>();
            services.AddScoped<INexoTradeService, NexoTradeService>();
            services.AddScoped<IAdminUserService, AdminUserService>();
            services.AddScoped<IKycReviewService, KycReviewService>();
            services.AddScoped<ILiquidationService, LiquidationService>();
            services.AddScoped<IEthereumVerificationService, EthereumVerificationService>();
            services.AddScoped<IPayoutProviderService, StripeAndCustodyPayoutService>();
            services.AddScoped<IWithdrawalService, WithdrawalService>();
            services.AddSingleton<IKycDocumentStorageService, EncryptedLocalKycDocumentStorageService>();

            // Price Oracle (Real + Distributed Cache Decorator)
            services.AddScoped<RealPriceOracleService>();
            services.AddScoped<IPriceOracleService>(sp =>
                new CachedPriceOracleService(
                    sp.GetRequiredService<RealPriceOracleService>(),
                    sp.GetRequiredService<IDistributedCache>(),
                    sp.GetRequiredService<ILogger<CachedPriceOracleService>>()));

            // Background Jobs
            services.AddScoped<OutboxProcessorJob>();
            services.AddScoped<LoanInterestAccrualJob>();
            services.AddScoped<LiquidationJob>();
            services.AddScoped<YieldDistributionJob>();
            services.AddScoped<LimitOrderJob>();

            // Repositories
            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
            services.AddScoped<IProjectRepository, ProjectRepository>();

            // Caching
            var redisConnection = configuration.GetConnectionString("RedisConnection");
            if (!string.IsNullOrEmpty(redisConnection))
            {
                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConnection;
                    options.InstanceName = "ProjectKakel_";
                });
            }
            else
            {
                services.AddDistributedMemoryCache();
            }

            services.AddMemoryCache();
            services.AddOutputCache(options =>
            {
                options.AddPolicy("PublicPages", b =>
                    b.Expire(TimeSpan.FromMinutes(5)).SetVaryByQuery("culture"));
            });
            services.AddHttpContextAccessor();

            // Health Checks (only probe Redis when configured)
            var healthChecks = services.AddHealthChecks()
                .AddCheck("Self", () => HealthCheckResult.Healthy())
                .AddSqlServer(defaultConnection, name: "sqlserver")
                .AddHangfire(options => { options.MinimumAvailableServers = 1; }, name: "hangfire");

            if (!string.IsNullOrEmpty(redisConnection))
            {
                healthChecks.AddRedis(redisConnection, name: "redis");
            }

            return services;
        }

        public static void RegisterRecurringJobs()
        {
            RecurringJob.AddOrUpdate<IBackgroundJobsService>("daily-auto-invest", service => service.ProcessAutoInvestmentsAsync(), Cron.Daily);
            RecurringJob.AddOrUpdate<OutboxProcessorJob>("outbox-processor", job => job.ProcessAsync(), "*/30 * * * * *");
            RecurringJob.AddOrUpdate<LoanInterestAccrualJob>("loan-interest-accrual", job => job.AccrueInterestAsync(), Cron.Daily);
            RecurringJob.AddOrUpdate<LimitOrderJob>("limit-order-processor", job => job.ProcessAsync(), "*/30 * * * * *");
        }
    }
}
