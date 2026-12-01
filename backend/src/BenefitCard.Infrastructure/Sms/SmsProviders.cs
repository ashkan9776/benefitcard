using System.Collections.Concurrent;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Infrastructure.Sms;

public sealed class SmsOptions
{
    public const string Section = "Sms";
    /// <summary>"Mock" (development only) or "Disabled". Production adapters are added per provider — see docs/INTEGRATIONS.md.</summary>
    public string Provider { get; set; } = "Disabled";
}

public sealed record MockSmsEntry(string Mobile, string Text, DateTimeOffset At, string MessageId);

/// <summary>
/// Development-only provider. Nothing leaves the machine: messages are written to the log and to an in-memory
/// outbox (exposed via /api/v1/dev/sms-outbox in Development only). Startup refuses this provider in Production.
/// </summary>
public sealed class MockSmsProvider(ILogger<MockSmsProvider> logger, TimeProvider clock) : ISmsProvider
{
    private static readonly ConcurrentQueue<MockSmsEntry> Outbox = new();
    public string Name => "mock";
    public bool IsMock => true;

    public static IReadOnlyList<MockSmsEntry> Recent(int take = 50) => Outbox.Reverse().Take(take).ToList();
    public static MockSmsEntry? LastFor(string mobile) => Outbox.Reverse().FirstOrDefault(e => e.Mobile == mobile);

    public Task<SmsSendResult> SendAsync(string mobile, string text, CancellationToken ct = default)
    {
        var id = $"mock-{Guid.NewGuid():N}";
        Outbox.Enqueue(new MockSmsEntry(mobile, text, clock.GetUtcNow(), id));
        while (Outbox.Count > 500) Outbox.TryDequeue(out _);
        logger.LogWarning("[MOCK SMS] to {Mobile}: {Text}", mobile, text);
        return Task.FromResult(new SmsSendResult(true, id, null));
    }

    public Task<IReadOnlyList<SmsDeliveryStatus>> GetDeliveryStatusAsync(IReadOnlyList<string> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SmsDeliveryStatus>>(ids.Select(i => new SmsDeliveryStatus(i, SmsStatus.Delivered, clock.GetUtcNow())).ToList());
}

/// <summary>Used when no provider is configured: every send is rejected and recorded as failed (visible in SMS history).</summary>
public sealed class DisabledSmsProvider(ILogger<DisabledSmsProvider> logger) : ISmsProvider
{
    public string Name => "disabled";
    public bool IsMock => false;

    public Task<SmsSendResult> SendAsync(string mobile, string text, CancellationToken ct = default)
    {
        logger.LogError("SMS provider is not configured; message to {Mobile} was not sent", BenefitCard.Domain.ValueObjects.MobileNumber.Mask(mobile));
        return Task.FromResult(new SmsSendResult(false, null, "SMS provider not configured"));
    }

    public Task<IReadOnlyList<SmsDeliveryStatus>> GetDeliveryStatusAsync(IReadOnlyList<string> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SmsDeliveryStatus>>([]);
}
