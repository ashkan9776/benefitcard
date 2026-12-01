using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Audit;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts.Dashboards;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Dashboards;

/// <summary>
/// Aggregates for the three dashboards. Financial figures are computed only from stored transactions/balances;
/// when none exist, HasData/KnownCount tell the UI to show "no data" instead of a fabricated zero.
/// "Spend"/"volume" = completed purchases.
/// </summary>
public sealed class DashboardService(IAppDbContext db, IRequestContext ctx, CardQueries cards, TransactionQueries transactions, TimeProvider clock)
{
    private const int Months = 12;

    public async Task<AdminDashboardDto> AdminAsync(CancellationToken ct)
    {
        var companies = new CountPair(await db.Companies.CountAsync(ct), await db.Companies.CountAsync(c => c.IsActive, ct));
        var users = new CountPair(await db.Users.CountAsync(ct), await db.Users.CountAsync(u => u.IsActive, ct));
        var cardStats = await CardStatsAsync(cards.Scoped(CardArea.Admin), ct);
        var txStats = await TransactionStatsAsync(transactions.Scoped(CardArea.Admin), null, ct);

        var since = SeriesStart();
        var issuance = await DailyCountsAsync(cards.Scoped(CardArea.Admin).Where(c => c.CreatedAt >= since).Select(c => c.CreatedAt), ct);
        var trend = await MonthlyTransactionsAsync(transactions.Scoped(CardArea.Admin), since, ct);

        var top = await db.Companies.AsNoTracking()
            .OrderByDescending(c => db.Cards.Count(k => k.CompanyId == c.Id)).Take(5)
            .Select(c => new CompanyRank(c.Id, c.Name, db.Cards.Count(k => k.CompanyId == c.Id), db.Cards.Count(k => k.CompanyId == c.Id && k.Status == CardStatus.Active), c.Memberships.Count(m => m.IsActive)))
            .ToListAsync(ct);
        var recent = await AuditQueryService.Project(db, db.AuditLogs.AsNoTracking().Where(a => !a.Action.StartsWith("auth.otp")).OrderByDescending(a => a.Id).Take(10)).ToListAsync(ct);

        return new AdminDashboardDto(companies, users, cardStats, txStats, issuance, trend, top, recent);
    }

    public async Task<CompanyDashboardDto> CompanyAsync(CancellationToken ct)
    {
        var companyId = ctx.RequireCompanyId();
        var name = await db.Companies.Where(c => c.Id == companyId).Select(c => c.Name).FirstAsync(ct);
        var members = db.CompanyMemberships.AsNoTracking().Where(m => m.CompanyId == companyId);
        var employees = new CountPair(await members.Select(m => m.UserId).Distinct().CountAsync(ct), await members.Where(m => m.IsActive).Select(m => m.UserId).Distinct().CountAsync(ct));

        var scopedCards = cards.Scoped(CardArea.Company);
        var cardStats = await CardStatsAsync(scopedCards, ct);
        var balance = await BalanceStatsAsync(scopedCards, ct);
        var monthStart = MonthStart();
        var txMonth = await TransactionStatsAsync(transactions.Scoped(CardArea.Company), monthStart, ct);
        var since = SeriesStart();
        var monthly = await MonthlyTransactionsAsync(transactions.Scoped(CardArea.Company), since, ct);
        var recent = await transactions.Project(transactions.Scoped(CardArea.Company).OrderByDescending(t => t.TransactionDate).Take(8), CardArea.Company).ToListAsync(ct);

        return new CompanyDashboardDto(companyId, name, employees, cardStats, balance, txMonth, Distribution(cardStats), monthly, recent);
    }

    public async Task<MeDashboardDto> PersonalAsync(CancellationToken ct)
    {
        var userId = ctx.RequireUserId();
        var fullName = await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
        var myCards = await cards.ProjectList(cards.Scoped(CardArea.Personal).OrderBy(c => c.Status).ThenByDescending(c => c.CreatedAt), revealSerial: false)
            .ToListAsync(ct);

        var tx = transactions.Scoped(CardArea.Personal);
        var monthStart = MonthStart();
        var lastMonthStart = PreviousMonthStart();
        var purchases = tx.Where(t => t.TransactionType == TransactionType.Purchase && t.Status == TransactionStatus.Completed);
        var spentThis = await purchases.Where(t => t.TransactionDate >= monthStart).SumAsync(t => (decimal?)t.Amount, ct) ?? 0;
        var spentLast = await purchases.Where(t => t.TransactionDate >= lastMonthStart && t.TransactionDate < monthStart).SumAsync(t => (decimal?)t.Amount, ct) ?? 0;
        var countThis = await tx.CountAsync(t => t.TransactionDate >= monthStart, ct);
        var hasData = await tx.AnyAsync(ct);
        var balance = await BalanceStatsAsync(cards.Scoped(CardArea.Personal), ct);

        var monthly = await MonthlyTransactionsAsync(tx, SeriesStart(6), ct, 6);
        var recent = await transactions.Project(tx.OrderByDescending(t => t.TransactionDate).Take(5), CardArea.Personal).ToListAsync(ct);
        return new MeDashboardDto(fullName, myCards, new PersonalSummary(spentThis, spentLast, countThis, balance, hasData), monthly, recent);
    }

    public async Task<MeBalanceDto> PersonalBalanceAsync(CancellationToken ct)
    {
        var scoped = cards.Scoped(CardArea.Personal);
        var list = await scoped.OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.SerialNumber, c.Status, c.Balance, c.BalanceUpdatedAt, c.BalanceSource, c.IsBalanceSimulated }).ToListAsync(ct);
        return new MeBalanceDto(await BalanceStatsAsync(scoped, ct),
            list.Select(c => new CardBalanceDto(c.Id, Domain.ValueObjects.CardSerial.Mask(c.SerialNumber), c.Status, c.Balance, c.BalanceUpdatedAt, c.BalanceSource, c.IsBalanceSimulated)).ToList());
    }

    public async Task<PersonalTransactionReportDto> PersonalReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Jalali.IranOffset).DateTime);
        var f = from ?? today.AddMonths(-6);
        var t = to ?? today;
        if (t < f) throw new AppValidationException("to", "بازه زمانی نامعتبر است.");
        if (t.DayNumber - f.DayNumber > 731) throw new AppValidationException("from", "حداکثر بازه گزارش دو سال است.");

        var q = transactions.Filter(transactions.Scoped(CardArea.Personal), CardArea.Personal, new TransactionListQuery { From = f, To = t })
            .Where(x => x.Status == TransactionStatus.Completed);
        var byType = await q.GroupBy(x => x.TransactionType)
            .Select(g => new TypeBreakdown(g.Key, g.Count(), g.Sum(x => x.Amount))).ToListAsync(ct);
        var start = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), Jalali.IranOffset);
        var months = Math.Clamp((t.Year - f.Year) * 12 + t.Month - f.Month + 1, 1, 24);
        var monthly = await MonthlyTransactionsAsync(q, start, ct, months);
        return new PersonalTransactionReportDto(f, t, byType.Sum(b => b.Count),
            byType.Where(b => b.Type == TransactionType.Purchase).Sum(b => b.Volume),
            byType.Where(b => b.Type == TransactionType.Refund).Sum(b => b.Volume), byType, monthly);
    }

    // ------------------------------------------------------------------ helpers

    private static async Task<CardStats> CardStatsAsync(IQueryable<Card> q, CancellationToken ct)
    {
        var groups = await q.GroupBy(c => c.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int Get(CardStatus s) => groups.FirstOrDefault(g => g.Key == s)?.Count ?? 0;
        var unassigned = await q.CountAsync(c => c.AssignedUserId == null && c.Status != CardStatus.Cancelled && c.Status != CardStatus.Expired, ct);
        return new CardStats(groups.Sum(g => g.Count), Get(CardStatus.Created), Get(CardStatus.Active), Get(CardStatus.Suspended),
            Get(CardStatus.Expired), Get(CardStatus.Cancelled), unassigned);
    }

    private static IReadOnlyList<StatusCount> Distribution(CardStats s) =>
    [
        new(CardStatus.Created, s.Created), new(CardStatus.Active, s.Active), new(CardStatus.Suspended, s.Suspended),
        new(CardStatus.Expired, s.Expired), new(CardStatus.Cancelled, s.Cancelled),
    ];

    private static async Task<BalanceStats> BalanceStatsAsync(IQueryable<Card> q, CancellationToken ct)
    {
        var live = q.Where(c => c.Status == CardStatus.Active || c.Status == CardStatus.Suspended);
        var known = await live.Where(c => c.Balance != null).Select(c => new { c.Balance, c.IsBalanceSimulated }).ToListAsync(ct);
        var unknown = await live.CountAsync(c => c.Balance == null, ct);
        return new BalanceStats(known.Sum(k => k.Balance!.Value), known.Count, unknown, known.Any(k => k.IsBalanceSimulated));
    }

    private static async Task<TransactionStats> TransactionStatsAsync(IQueryable<CardTransaction> q, DateTimeOffset? since, CancellationToken ct)
    {
        var hasData = await q.AnyAsync(ct);
        if (since is { } s) q = q.Where(t => t.TransactionDate >= s);
        var count = await q.CountAsync(ct);
        var volume = await q.Where(t => t.TransactionType == TransactionType.Purchase && t.Status == TransactionStatus.Completed).SumAsync(t => (decimal?)t.Amount, ct) ?? 0;
        var simulated = await q.AnyAsync(t => t.IsSimulated, ct);
        return new TransactionStats(count, volume, hasData, simulated);
    }

    private async Task<IReadOnlyList<PeriodPoint>> DailyCountsAsync(IQueryable<DateTimeOffset> dates, CancellationToken ct)
    {
        var daily = await dates.GroupBy(d => new { d.Year, d.Month, d.Day }).Select(g => new { g.Key.Year, g.Key.Month, g.Key.Day, Count = g.Count() }).ToListAsync(ct);
        return Bucket(daily.Select(d => (new DateTime(d.Year, d.Month, d.Day), d.Count, 0m)), Months);
    }

    private async Task<IReadOnlyList<PeriodPoint>> MonthlyTransactionsAsync(IQueryable<CardTransaction> q, DateTimeOffset since, CancellationToken ct, int months = Months)
    {
        var daily = await q.Where(t => t.TransactionDate >= since)
            .GroupBy(t => new { t.TransactionDate.Year, t.TransactionDate.Month, t.TransactionDate.Day })
            .Select(g => new
            {
                g.Key.Year, g.Key.Month, g.Key.Day, Count = g.Count(),
                Volume = g.Where(t => t.TransactionType == TransactionType.Purchase && t.Status == TransactionStatus.Completed).Sum(t => (decimal?)t.Amount) ?? 0,
            }).ToListAsync(ct);
        return Bucket(daily.Select(d => (new DateTime(d.Year, d.Month, d.Day), d.Count, d.Volume)), months);
    }

    /// <summary>Folds daily (Gregorian, UTC-day) aggregates into Jalali months, filling empty months with zero.</summary>
    private IReadOnlyList<PeriodPoint> Bucket(IEnumerable<(DateTime Day, int Count, decimal Volume)> daily, int months)
    {
        var map = new Dictionary<(int, int), (int Count, decimal Volume)>();
        foreach (var (day, count, volume) in daily)
        {
            var key = Jalali.YearMonth(day);
            var cur = map.GetValueOrDefault(key);
            map[key] = (cur.Count + count, cur.Volume + volume);
        }
        return Jalali.LastMonths(clock.GetUtcNow(), months)
            .Select(m => { var v = map.GetValueOrDefault(m); return new PeriodPoint(Jalali.Label(m.Year, m.Month), m.Year, m.Month, v.Count, v.Volume); })
            .ToList();
    }

    private DateTimeOffset MonthStart() { var (y, m) = Jalali.YearMonth(clock.GetUtcNow()); return Jalali.StartOfMonth(y, m); }
    private DateTimeOffset PreviousMonthStart() { var l = Jalali.LastMonths(clock.GetUtcNow(), 2)[0]; return Jalali.StartOfMonth(l.Year, l.Month); }
    private DateTimeOffset SeriesStart(int months = Months) { var f = Jalali.LastMonths(clock.GetUtcNow(), months)[0]; return Jalali.StartOfMonth(f.Year, f.Month); }
}
