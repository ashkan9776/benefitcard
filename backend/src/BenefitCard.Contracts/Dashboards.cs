using BenefitCard.Contracts.Audit;
using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Dashboards;

public sealed record CountPair(int Total, int Active);

public sealed record CardStats(int Total, int Created, int Active, int Suspended, int Expired, int Cancelled, int Unassigned);

/// <summary>HasData=false means no transaction source has produced data — UI must not show zero as a real figure.</summary>
public sealed record TransactionStats(int Count, decimal Volume, bool HasData, bool IncludesSimulated);

/// <summary>Period is a Jalali "yyyy/MM" label; Year/Month are Jalali numbers for sorting.</summary>
public sealed record PeriodPoint(string Period, int Year, int Month, int Count, decimal Volume);

public sealed record StatusCount(CardStatus Status, int Count);

public sealed record CompanyRank(Guid CompanyId, string Name, int CardCount, int ActiveCardCount, int MemberCount);

public sealed record BalanceStats(decimal Total, int KnownCount, int UnknownCount, bool IncludesSimulated);

public sealed record AdminDashboardDto(
    CountPair Companies, CountPair Users, CardStats Cards, TransactionStats Transactions,
    IReadOnlyList<PeriodPoint> CardIssuance, IReadOnlyList<PeriodPoint> TransactionTrend,
    IReadOnlyList<CompanyRank> TopCompanies, IReadOnlyList<AuditLogDto> RecentActivity);

public sealed record CompanyDashboardDto(
    Guid CompanyId, string CompanyName, CountPair Employees, CardStats Cards, BalanceStats Balance,
    TransactionStats TransactionsThisMonth, IReadOnlyList<StatusCount> CardDistribution,
    IReadOnlyList<PeriodPoint> MonthlyTransactions, IReadOnlyList<TransactionDto> RecentTransactions);

public sealed record PersonalSummary(decimal SpentThisMonth, decimal SpentLastMonth, int TransactionsThisMonth, BalanceStats Balance, bool HasTransactionData);

public sealed record MeDashboardDto(
    string FullName, IReadOnlyList<CardListItemDto> Cards, PersonalSummary Summary,
    IReadOnlyList<PeriodPoint> MonthlySpending, IReadOnlyList<TransactionDto> RecentTransactions);

public sealed record MeBalanceDto(BalanceStats Total, IReadOnlyList<CardBalanceDto> Cards);
public sealed record CardBalanceDto(Guid CardId, string SerialMasked, CardStatus Status, decimal? Balance, DateTimeOffset? AsOf, string? Source, bool IsSimulated);

public sealed record TypeBreakdown(TransactionType Type, int Count, decimal Volume);
public sealed record PersonalTransactionReportDto(DateOnly From, DateOnly To, int Count, decimal Spent, decimal Refunded, IReadOnlyList<TypeBreakdown> ByType, IReadOnlyList<PeriodPoint> Monthly);
