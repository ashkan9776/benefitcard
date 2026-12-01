using BenefitCard.Domain.Enums;

namespace BenefitCard.Domain.Rules;

/// <summary>
/// Allowed card status transitions:
///   Created   → Active (requires holder), Cancelled
///   Active    → Suspended, Expired, Cancelled
///   Suspended → Active (requires holder), Expired, Cancelled
///   Expired   → (terminal)
///   Cancelled → (terminal)
/// </summary>
public static class CardStatusRules
{
    private static readonly Dictionary<CardStatus, CardStatus[]> Allowed = new()
    {
        [CardStatus.Created] = [CardStatus.Active, CardStatus.Cancelled],
        [CardStatus.Active] = [CardStatus.Suspended, CardStatus.Expired, CardStatus.Cancelled],
        [CardStatus.Suspended] = [CardStatus.Active, CardStatus.Expired, CardStatus.Cancelled],
        [CardStatus.Expired] = [],
        [CardStatus.Cancelled] = [],
    };

    public static bool CanTransition(CardStatus from, CardStatus to) => Allowed[from].Contains(to);
    public static IReadOnlyList<CardStatus> NextStatuses(CardStatus from) => Allowed[from];
    public static bool IsTerminal(CardStatus s) => Allowed[s].Length == 0;

    /// <summary>A card can receive a holder while it is not terminal and has no current holder.</summary>
    public static bool IsAssignable(CardStatus s) => s is CardStatus.Created or CardStatus.Suspended;

    /// <summary>An active card must be suspended before its holder can be removed (no silently-orphaned live cards).</summary>
    public static bool IsUnassignable(CardStatus s) => s is CardStatus.Created or CardStatus.Suspended;
}
