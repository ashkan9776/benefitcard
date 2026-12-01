using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Cards;

public class CardListQuery : PageQuery
{
    public CardStatus? Status { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? UserId { get; set; }
    public bool? Assigned { get; set; }
    public DateOnly? ExpiresFrom { get; set; }
    public DateOnly? ExpiresTo { get; set; }
    public Guid? BatchId { get; set; }
}

/// <summary>
/// Serial is the full internal serial for system admins only; company and personal views receive null
/// and must use SerialMasked.
/// </summary>
public sealed record CardListItemDto(
    Guid Id, string? Serial, string SerialMasked, CardStatus Status,
    Guid? CompanyId, string? CompanyName, Guid? AssignedUserId, string? HolderName, string? HolderMobile,
    DateOnly ExpirationDate, decimal? Balance, DateTimeOffset? BalanceUpdatedAt, bool IsBalanceSimulated,
    string? Label, DateTimeOffset CreatedAt);

public sealed record CardDetailDto(
    Guid Id, string? Serial, string SerialMasked, string? CardNumberMasked, CardStatus Status,
    IReadOnlyList<CardStatus> AllowedTransitions,
    Guid? CompanyId, string? CompanyName, Guid? AssignedUserId, string? HolderName, string? HolderMobile,
    DateOnly ExpirationDate, decimal? Balance, DateTimeOffset? BalanceUpdatedAt, string? BalanceSource, bool IsBalanceSimulated,
    string? Label, Guid? BatchId, DateTimeOffset? ActivatedAt, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt,
    IReadOnlyList<CardAssignmentDto> AssignmentHistory, string? RowVersion);

public sealed record CardAssignmentDto(
    Guid Id, AssignmentAction Action, Guid? CompanyId, string? CompanyName, Guid? UserId, string? UserName,
    string? ActorName, string? Reason, DateTimeOffset CreatedAt);

public sealed record CreateCardRequest(DateOnly? ExpirationDate, Guid? CompanyId, string? Label);

public sealed record BulkCreateCardsRequest(int Quantity, DateOnly? ExpirationDate, Guid? CompanyId, string? Label, string IdempotencyKey);

public sealed record GeneratedCardDto(Guid Id, string Serial);

public sealed record BulkCreateCardsResult(Guid BatchId, int Quantity, bool Replayed, DateOnly ExpirationDate, Guid? CompanyId, IReadOnlyList<GeneratedCardDto> Cards);

public sealed record CardBatchDto(Guid Id, int Quantity, DateOnly ExpirationDate, Guid? CompanyId, string? CompanyName, string? Label, string CreatedBy, DateTimeOffset CreatedAt);

/// <summary>Assigns every card to CompanyId and, when UserId is given, to that member. All-or-nothing.</summary>
public sealed record AssignCardsRequest(IReadOnlyList<Guid> CardIds, Guid CompanyId, Guid? UserId, string? Reason);

/// <summary>Scope "user" removes only the holder; "company" also releases the card from the company.</summary>
public sealed record UnassignCardsRequest(IReadOnlyList<Guid> CardIds, string Scope, string? Reason);

public sealed record BulkCardOperationResult(int Affected, IReadOnlyList<Guid> CardIds);

public sealed record ChangeCardStatusRequest(CardStatus Status, string? Reason, string? RowVersion);

public sealed record SendCardSmsRequest(string? TemplateCode);
