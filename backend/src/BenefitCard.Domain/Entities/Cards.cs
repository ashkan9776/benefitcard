using BenefitCard.Domain.Common;
// Entity "Card" is persisted to table "BenefitCards" (named Card to avoid clashing with the BenefitCard root namespace).
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.Exceptions;
using BenefitCard.Domain.Rules;
using BenefitCard.Domain.ValueObjects;

namespace BenefitCard.Domain.Entities;

public class Card : Entity, IHasTimestamps, IHasRowVersion
{
    private Card() { }

    /// <summary>Internal 16-digit serial (not a PAN). Unique.</summary>
    public string SerialNumber { get; private set; } = null!;
    public Guid? BatchId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Company? Company { get; private set; }
    public Guid? AssignedUserId { get; private set; }
    public User? AssignedUser { get; private set; }
    /// <summary>Masked PAN supplied by an external issuer integration, when one exists.</summary>
    public string? CardNumberMasked { get; private set; }
    /// <summary>HMAC of the PAN for lookup from issuer callbacks. Never the PAN itself.</summary>
    public string? CardNumberHash { get; private set; }
    public CardStatus Status { get; private set; } = CardStatus.Created;
    public DateOnly ExpirationDate { get; private set; }
    public string? Label { get; private set; }

    /// <summary>Last known balance. Null = unknown (no balance source configured). Never fabricated.</summary>
    public decimal? Balance { get; private set; }
    public DateTimeOffset? BalanceUpdatedAt { get; private set; }
    /// <summary>Where the balance came from: "internal", an integration name, or "simulated" (dev mock / demo seed).</summary>
    public string? BalanceSource { get; private set; }
    public bool IsBalanceSimulated { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }
    public DateTimeOffset? ExpiryNotifiedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public static Card Create(string serial, DateOnly expirationDate, Guid? batchId, string? label = null)
    {
        if (!CardSerial.IsValid(serial)) throw new ArgumentException("Invalid serial", nameof(serial));
        return new Card { SerialNumber = serial, ExpirationDate = expirationDate, BatchId = batchId, Label = label };
    }

    public void AssignToCompany(Guid companyId)
    {
        if (CardStatusRules.IsTerminal(Status))
            throw new DomainException(DomainErrors.CardNotAssignable, "کارت باطل یا منقضی شده قابل تخصیص نیست.");
        if (CompanyId is not null && CompanyId != companyId && AssignedUserId is not null)
            throw new DomainException(DomainErrors.CardAlreadyAssigned, "کارت به کاربر دیگری در شرکت دیگری تخصیص داده شده است.");
        CompanyId = companyId;
    }

    public void AssignToUser(Guid companyId, Guid userId)
    {
        if (!CardStatusRules.IsAssignable(Status))
            throw new DomainException(DomainErrors.CardNotAssignable, $"کارت در وضعیت {Status} قابل تخصیص نیست.");
        if (AssignedUserId is not null && AssignedUserId != userId)
            throw new DomainException(DomainErrors.CardAlreadyAssigned, "کارت قبلاً به کاربر دیگری تخصیص داده شده است.");
        if (CompanyId is not null && CompanyId != companyId)
            throw new DomainException(DomainErrors.CardAlreadyAssigned, "کارت متعلق به شرکت دیگری است.");
        CompanyId = companyId;
        AssignedUserId = userId;
    }

    public void UnassignUser()
    {
        if (AssignedUserId is null)
            throw new DomainException(DomainErrors.CardNotUnassignable, "کارت به کاربری تخصیص داده نشده است.");
        if (!CardStatusRules.IsUnassignable(Status))
            throw new DomainException(DomainErrors.CardNotUnassignable, "کارت فعال باید ابتدا مسدود شود.");
        AssignedUserId = null;
    }

    public void UnassignCompany()
    {
        if (AssignedUserId is not null) UnassignUser();
        if (!CardStatusRules.IsUnassignable(Status))
            throw new DomainException(DomainErrors.CardNotUnassignable, "کارت فعال باید ابتدا مسدود شود.");
        CompanyId = null;
    }

    public void ChangeStatus(CardStatus target, DateTimeOffset now)
    {
        if (target == Status) return;
        if (!CardStatusRules.CanTransition(Status, target))
            throw new DomainException(DomainErrors.InvalidStatusTransition, $"تغییر وضعیت از {Status} به {target} مجاز نیست.");
        if (target == CardStatus.Active)
        {
            if (AssignedUserId is null || CompanyId is null)
                throw new DomainException(DomainErrors.CardRequiresHolder, "فعال‌سازی کارت بدون دارنده امکان‌پذیر نیست.");
            if (ExpirationDate < DateOnly.FromDateTime(now.UtcDateTime))
                throw new DomainException(DomainErrors.InvalidStatusTransition, "کارت منقضی شده قابل فعال‌سازی نیست.");
            ActivatedAt ??= now;
        }
        Status = target;
    }

    public void SetIssuerCardNumber(string masked, string hash) { CardNumberMasked = masked; CardNumberHash = hash; }

    public void UpdateBalance(decimal? balance, string source, bool simulated, DateTimeOffset at)
    {
        Balance = balance;
        BalanceSource = source;
        IsBalanceSimulated = simulated;
        BalanceUpdatedAt = at;
    }

    public void MarkExpiryNotified(DateTimeOffset at) => ExpiryNotifiedAt = at;
}

public class CardBatch : Entity
{
    public string IdempotencyKey { get; set; } = null!;
    public int Quantity { get; set; }
    public DateOnly ExpirationDate { get; set; }
    public Guid? CompanyId { get; set; }
    public string? Label { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>SHA-256 of the request parameters: reusing a key with different parameters is a conflict.</summary>
    public string RequestFingerprint { get; set; } = null!;
}

public class CardAssignmentHistory : Entity
{
    public Guid CardId { get; set; }
    public AssignmentAction Action { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? PreviousCompanyId { get; set; }
    public Guid? PreviousUserId { get; set; }
    public Guid ActorUserId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Immutable transaction record. No update path exists in the application; corrections are made
/// by posting a new Adjustment that references <see cref="CorrectsTransactionId"/>.
/// </summary>
public class CardTransaction : Entity
{
    public Guid BenefitCardId { get; set; }
    public Card Card { get; set; } = null!;
    /// <summary>Card label captured at ingestion so history stays readable after reassignment.</summary>
    public string CardSerialMasked { get; set; } = null!;
    public Guid? CompanyId { get; set; }
    public Guid? UserId { get; set; }
    public decimal Amount { get; set; }
    public TransactionType TransactionType { get; set; }
    public TransactionStatus Status { get; set; }
    public DateTimeOffset TransactionDate { get; set; }
    public string? MerchantName { get; set; }
    public string ReferenceNumber { get; set; } = null!;
    /// <summary>Origin system: integration name, "internal", or "simulated".</summary>
    public string Source { get; set; } = null!;
    public bool IsSimulated { get; set; }
    public Guid? CorrectsTransactionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
