using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Audit;

public class AuditListQuery : PageQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public Guid? CompanyId { get; set; }
    public AuditResult? Result { get; set; }
}

public sealed record AuditLogDto(
    long Id, Guid? ActorUserId, string? ActorName, string Action, string? EntityType, string? EntityId,
    Guid? CompanyId, string? CompanyName, string? RequestId, string? IpAddress, string? UserAgent,
    string? OldValues, string? NewValues, AuditResult Result, string? Details, DateTimeOffset CreatedAt);
