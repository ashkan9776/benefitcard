using BenefitCard.Application.Features.Audit;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Companies;
using BenefitCard.Application.Features.Dashboards;
using BenefitCard.Application.Features.Imports;
using BenefitCard.Application.Features.Jobs;
using BenefitCard.Application.Features.Memberships;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Features.Reports;
using BenefitCard.Application.Features.Settings;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Features.Users;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BenefitCard.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<OtpOptions>(config.GetSection(OtpOptions.Section));
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        // Feature services are concrete: no interface without a second implementation.
        services.AddScoped<PrincipalResolver>();
        services.AddScoped<AuthService>();
        services.AddScoped<SettingsService>();
        services.AddScoped<SmsService>();
        services.AddScoped<CompanyService>();
        services.AddScoped<UserService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<UserImportService>();
        services.AddScoped<MembershipService>();
        services.AddScoped<CardQueries>();
        services.AddScoped<CardService>();
        services.AddScoped<TransactionQueries>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ReportService>();
        services.AddScoped<AuditQueryService>();

        // Background jobs
        services.AddScoped<SmsDispatchJob>();
        services.AddScoped<UserImportJob>();
        services.AddScoped<CardExpirationJob>();
        services.AddScoped<ExpiryReminderJob>();
        services.AddScoped<CardDataSyncJob>();
        services.AddScoped<SmsDeliveryStatusJob>();
        services.AddScoped<HousekeepingJob>();
        return services;
    }
}
