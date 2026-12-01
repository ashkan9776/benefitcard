using BenefitCard.Application.Interfaces;
using BenefitCard.Infrastructure.Authentication;
using BenefitCard.Infrastructure.BackgroundJobs;
using BenefitCard.Infrastructure.ExternalServices;
using BenefitCard.Infrastructure.Logging;
using BenefitCard.Infrastructure.Persistence.Context;
using BenefitCard.Infrastructure.Persistence.Seeding;
using BenefitCard.Infrastructure.Reports;
using BenefitCard.Infrastructure.Sms;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BenefitCard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        var connectionString = config.GetConnectionString("Default")
                               ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<AppDbContext>(o => o
            .UseSqlServer(connectionString, sql => sql.CommandTimeout(60))
            // Required navigations into filtered entities are intentional (filters are consistent along those edges).
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddScoped<RequestContext>();
        services.AddScoped<IRequestContext>(sp => sp.GetRequiredService<RequestContext>());
        services.AddScoped<DataScope>();
        services.AddScoped<IDataScope>(sp => sp.GetRequiredService<DataScope>());

        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.Configure<SecurityOptions>(config.GetSection(SecurityOptions.Section));
        services.Configure<SmsOptions>(config.GetSection(SmsOptions.Section));
        services.Configure<IntegrationOptions>(config.GetSection(IntegrationOptions.Section));
        services.Configure<ReportOptions>(config.GetSection(ReportOptions.Section));
        services.Configure<DemoOptions>(config.GetSection(DemoOptions.Section));
        services.Configure<BackgroundJobOptions>(config.GetSection(BackgroundJobOptions.Section));

        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<ISecretHasher, HmacSecretHasher>();
        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddSingleton<IReportRenderer, ReportRenderer>();
        services.AddSingleton<IUserImportReader, ExcelUserImportReader>();

        // ---- External integrations: mock/simulated adapters are refused outside Development ----
        var sms = config.GetSection(SmsOptions.Section).Get<SmsOptions>() ?? new SmsOptions();
        var integrations = config.GetSection(IntegrationOptions.Section).Get<IntegrationOptions>() ?? new IntegrationOptions();
        var devLike = env.IsDevelopment() || env.IsEnvironment("Testing");

        switch (sms.Provider)
        {
            case "Mock" when devLike: services.AddSingleton<ISmsProvider, MockSmsProvider>(); break;
            case "Mock": throw new InvalidOperationException("Sms:Provider=Mock is not allowed outside Development.");
            case "Disabled": services.AddSingleton<ISmsProvider, DisabledSmsProvider>(); break;
            case "BatabJam":
            {
                // Demo users have invented mobile numbers that may belong to real people: never combine them with a real gateway.
                if (config.GetValue<bool>("DemoMode:Enabled"))
                    throw new InvalidOperationException("Sms:Provider=BatabJam cannot be used while DemoMode:Enabled=true (demo mobiles may belong to real people). Disable demo mode or use a database without demo data.");
                var bj = config.GetSection(BatabJamOptions.Section).Get<BatabJamOptions>() ?? new BatabJamOptions();
                var missing = bj.Validate();
                if (missing.Count > 0)
                    throw new InvalidOperationException($"Sms:Provider=BatabJam but Sms:BatabJam is incomplete: {string.Join(", ", missing)} (set Sms__BatabJam__* environment variables / user-secrets).");
                services.Configure<BatabJamOptions>(config.GetSection(BatabJamOptions.Section));
                services.AddHttpClient<ISmsProvider, BatabJamSmsProvider>(c =>
                {
                    c.BaseAddress = new Uri(bj.RelayBaseUrl.TrimEnd('/') + "/");
                    c.Timeout = TimeSpan.FromSeconds(Math.Clamp(bj.TimeoutSeconds, 5, 120));
                    c.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
                });
                break;
            }
            default: throw new InvalidOperationException($"Unknown Sms:Provider '{sms.Provider}'. See docs/INTEGRATIONS.md.");
        }

        switch (integrations.TransactionProvider)
        {
            case "Simulated" when devLike: services.AddSingleton<ITransactionProvider, SimulatedTransactionProvider>(); break;
            case "None": services.AddSingleton<ITransactionProvider, NoTransactionProvider>(); break;
            default: throw new InvalidOperationException($"Integrations:TransactionProvider '{integrations.TransactionProvider}' is not available in {env.EnvironmentName}.");
        }
        switch (integrations.BalanceProvider)
        {
            case "Simulated" when devLike: services.AddSingleton<IBalanceProvider, SimulatedBalanceProvider>(); break;
            case "None": services.AddSingleton<IBalanceProvider, NoBalanceProvider>(); break;
            default: throw new InvalidOperationException($"Integrations:BalanceProvider '{integrations.BalanceProvider}' is not available in {env.EnvironmentName}.");
        }
        services.AddSingleton<ICardIssuerProvider, NoCardIssuer>();

        // ---- Background jobs ----
        var jobs = config.GetSection(BackgroundJobOptions.Section).Get<BackgroundJobOptions>() ?? new BackgroundJobOptions();
        if (jobs.Mode == "Hangfire")
        {
            services.AddHangfire(h => h
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(connectionString, new SqlServerStorageOptions { SchemaName = "hangfire", PrepareSchemaIfNecessary = true }));
            services.AddHangfireServer(o => { o.WorkerCount = jobs.WorkerCount; o.ServerName = Environment.MachineName; });
            services.AddSingleton<IBackgroundJobScheduler, HangfireJobScheduler>();
        }
        else services.AddSingleton<IBackgroundJobScheduler, InlineJobScheduler>();

        services.AddScoped<ReferenceDataSeeder>();
        services.AddScoped<AdminBootstrapper>();
        services.AddScoped<DemoSeeder>();
        return services;
    }
}
