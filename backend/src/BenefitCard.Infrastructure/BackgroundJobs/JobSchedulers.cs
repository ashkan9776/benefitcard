using System.Linq.Expressions;
using BenefitCard.Application.Features.Jobs;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Interfaces;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Infrastructure.BackgroundJobs;

public sealed class BackgroundJobOptions
{
    public const string Section = "BackgroundJobs";
    /// <summary>"Hangfire" (persistent queue in SQL Server, retries) or "Inline" (run immediately; tests / minimal dev).</summary>
    public string Mode { get; set; } = "Hangfire";
    public int WorkerCount { get; set; } = 4;
    public bool RegisterRecurringJobs { get; set; } = true;
}

/// <summary>Persistent jobs with automatic retries (Hangfire default: 10 attempts with back-off).</summary>
public sealed class HangfireJobScheduler(IBackgroundJobClient client) : IBackgroundJobScheduler
{
    public void Enqueue<TJob>(Expression<Func<TJob, Task>> call) where TJob : class => client.Enqueue(call);
}

/// <summary>Runs the job synchronously in its own DI scope. Used by tests and when Hangfire is disabled.</summary>
public sealed class InlineJobScheduler(IServiceScopeFactory scopes, ILogger<InlineJobScheduler> logger) : IBackgroundJobScheduler
{
    public void Enqueue<TJob>(Expression<Func<TJob, Task>> call) where TJob : class
    {
        var fn = call.Compile();
        using var scope = scopes.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<TJob>();
        try { fn(job).GetAwaiter().GetResult(); }
        catch (Exception ex) { logger.LogError(ex, "Inline job {Job} failed", typeof(TJob).Name); }
    }
}

public static class RecurringJobs
{
    /// <summary>Times are UTC. 23:30 UTC ≈ 03:00 Tehran.</summary>
    public static void Register(IRecurringJobManager jobs)
    {
        jobs.AddOrUpdate<CardExpirationJob>("cards-expire", j => j.RunAsync(CancellationToken.None), "30 23 * * *");
        jobs.AddOrUpdate<ExpiryReminderJob>("cards-expiry-reminder", j => j.RunAsync(CancellationToken.None), "0 5 * * *");
        jobs.AddOrUpdate<CardDataSyncJob>("card-data-sync", j => j.RunAsync(CancellationToken.None), "*/15 * * * *");
        jobs.AddOrUpdate<SmsDispatchJob>("sms-retry", j => j.RetryQueuedAsync(CancellationToken.None), "*/5 * * * *");
        jobs.AddOrUpdate<SmsDeliveryStatusJob>("sms-delivery-status", j => j.RunAsync(CancellationToken.None), "*/10 * * * *");
        jobs.AddOrUpdate<HousekeepingJob>("housekeeping", j => j.RunAsync(CancellationToken.None), "0 0 * * *");
    }
}
