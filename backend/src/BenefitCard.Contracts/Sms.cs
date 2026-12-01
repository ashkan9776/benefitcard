using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Sms;

public class SmsListQuery : PageQuery
{
    public SmsStatus? Status { get; set; }
    public SmsCategory? Category { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? CompanyId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public sealed record SmsMessageDto(
    Guid Id, string Mobile, string Body, SmsCategory Category, string? TemplateCode, SmsStatus Status,
    string? Provider, int Attempts, string? LastError, Guid? BatchId, Guid? UserId, string? UserName, Guid? CompanyId,
    DateTimeOffset CreatedAt, DateTimeOffset? SentAt, DateTimeOffset? DeliveredAt);

public sealed record SmsTemplateDto(Guid Id, string Code, string Name, string Body, SmsCategory Category, bool IsActive, bool IsSystem);
public sealed record UpsertSmsTemplateRequest(string Code, string Name, string Body, SmsCategory Category, bool IsActive);

/// <summary>Exactly one of UserId / Mobile. Exactly one of TemplateCode / Body.</summary>
public sealed record SendSmsRequest(Guid? UserId, string? Mobile, string? TemplateCode, string? Body);

/// <summary>RecipientType: "users" (UserIds), "company" (all active members of CompanyId), "mobiles" (raw list).</summary>
public sealed record BulkSmsRequest(string RecipientType, IReadOnlyList<Guid>? UserIds, Guid? CompanyId, IReadOnlyList<string>? Mobiles, string? TemplateCode, string? Body);

public sealed record SmsPreviewRequest(string? TemplateCode, string? Body, Guid? UserId);
public sealed record SmsPreviewDto(string Text, int Characters, int Segments);

public sealed record BulkSmsResult(Guid BatchId, int RecipientCount, int SkippedCount);
