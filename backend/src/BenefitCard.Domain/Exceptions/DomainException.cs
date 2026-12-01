namespace BenefitCard.Domain.Exceptions;

/// <summary>A business rule was violated. Mapped to HTTP 409/422 by the API layer.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public static class DomainErrors
{
    public const string InvalidStatusTransition = "INVALID_STATUS_TRANSITION";
    public const string CardNotAssignable = "CARD_NOT_ASSIGNABLE";
    public const string CardAlreadyAssigned = "CARD_ALREADY_ASSIGNED";
    public const string CardNotUnassignable = "CARD_NOT_UNASSIGNABLE";
    public const string CardRequiresHolder = "CARD_REQUIRES_HOLDER";
    public const string MembershipInactive = "MEMBERSHIP_INACTIVE";
    public const string InvalidMobile = "INVALID_MOBILE";
    public const string InvalidNationalId = "INVALID_NATIONAL_ID";
}
