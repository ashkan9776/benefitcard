using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Infrastructure.Persistence.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Infrastructure.Logging;

public sealed class AuditLogger(AppDbContext db, IRequestContext ctx, IServiceScopeFactory scopes, TimeProvider clock, ILogger<AuditLogger> logger) : IAuditLogger
{
    private const int MaxJson = 4000;

    public void Add(string action, string? entityType = null, object? entityId = null, Guid? companyId = null,
        object? oldValues = null, object? newValues = null, AuditResult result = AuditResult.Success, string? details = null)
        => db.AuditLogs.Add(Build(action, entityType, entityId, companyId, oldValues, newValues, result, details, null));

    public async Task WriteNowAsync(string action, string? entityType = null, object? entityId = null, Guid? companyId = null,
        object? oldValues = null, object? newValues = null, AuditResult result = AuditResult.Success, string? details = null,
        Guid? actorUserIdOverride = null, CancellationToken ct = default)
    {
        // Captured from THIS request before switching to an independent unit of work.
        var row = Build(action, entityType, entityId, companyId, oldValues, newValues, result, details, actorUserIdOverride);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var other = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            other.AuditLogs.Add(row);
            await other.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Never let audit storage failure mask the original outcome; it is still in the structured log.
            logger.LogError(ex, "Failed to persist audit entry {Action}", action);
        }
    }

    private AuditLog Build(string action, string? entityType, object? entityId, Guid? companyId, object? oldValues, object? newValues,
        AuditResult result, string? details, Guid? actorOverride)
    {
        logger.LogInformation("AUDIT {Action} {EntityType}:{EntityId} result={Result} actor={Actor}", action, entityType, entityId, result, actorOverride ?? ctx.UserId);
        return new AuditLog
        {
            ActorUserId = actorOverride ?? ctx.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            CompanyId = companyId,
            RequestId = ctx.RequestId,
            IpAddress = ctx.IpAddress,
            UserAgent = Truncate(ctx.UserAgent, 300),
            OldValues = Truncate(AppJson.Serialize(oldValues), MaxJson),
            NewValues = Truncate(AppJson.Serialize(newValues), MaxJson),
            Result = result,
            Details = Truncate(details, 1000),
            CreatedAt = clock.GetUtcNow(),
        };
    }

    private static string? Truncate(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
