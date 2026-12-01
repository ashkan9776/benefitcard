using BenefitCard.Domain.Common;
using BenefitCard.Domain.Enums;

namespace BenefitCard.Domain.Entities;

/// <summary>Append-only. The DbContext rejects updates/deletes and a database trigger enforces the same.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = null!;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public Guid? CompanyId { get; set; }
    public string? RequestId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public AuditResult Result { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class SmsMessage : Entity
{
    public string Mobile { get; set; } = null!;
    /// <summary>Message text. For OTP messages the code is redacted before persistence.</summary>
    public string Body { get; set; } = null!;
    public SmsCategory Category { get; set; }
    public string? TemplateCode { get; set; }
    public SmsStatus Status { get; set; } = SmsStatus.Queued;
    public string? Provider { get; set; }
    public string? ProviderMessageId { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public Guid? BatchId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? CardId { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}

public class NotificationTemplate : Entity, IHasTimestamps
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    /// <summary>Supports placeholders: {name} {company} {card} {expiry} {status}.</summary>
    public string Body { get; set; } = null!;
    public SmsCategory Category { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSystem { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public class ImportJob : Entity
{
    public string Type { get; set; } = "users";
    public string FileName { get; set; } = null!;
    public string FileHash { get; set; } = null!;
    public ImportJobStatus Status { get; set; }
    public Guid? CompanyId { get; set; }
    public int? RoleId { get; set; }
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int InvalidRows { get; set; }
    public int SuccessCount { get; set; }
    public int FailedCount { get; set; }
    public int SkippedCount { get; set; }
    public string? Error { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public ICollection<ImportJobRow> Rows { get; set; } = new List<ImportJobRow>();
}

public class ImportJobRow
{
    public long Id { get; set; }
    public Guid ImportJobId { get; set; }
    public int RowNumber { get; set; }
    public string? Mobile { get; set; }
    public string? FullName { get; set; }
    public string? NationalCode { get; set; }
    public string? EmployeeCode { get; set; }
    public ImportRowStatus Status { get; set; }
    public string? Error { get; set; }
    public Guid? UserId { get; set; }
}

public class SystemSetting
{
    public string Key { get; set; } = null!;
    public string Value { get; set; } = null!;
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}
