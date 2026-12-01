using System.Linq.Expressions;
using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Transactions;

/// <summary>Read-only. Transactions are immutable — there is intentionally no update or delete path.</summary>
public sealed class TransactionQueries(IAppDbContext db, IRequestContext ctx)
{
    private static readonly Dictionary<string, Expression<Func<CardTransaction, object?>>> Sorts = new()
    {
        ["transactionDate"] = t => t.TransactionDate,
        ["amount"] = t => t.Amount,
        ["type"] = t => t.TransactionType,
        ["status"] = t => t.Status,
        ["merchant"] = t => t.MerchantName,
    };

    public IQueryable<CardTransaction> Scoped(CardArea area)
    {
        var q = db.CardTransactions.AsNoTracking();
        switch (area)
        {
            case CardArea.Admin: return q;
            case CardArea.Company:
                var companyId = ctx.RequireCompanyId();
                return q.Where(t => t.CompanyId == companyId);
            case CardArea.Personal:
                var userId = ctx.RequireUserId();
                return q.Where(t => t.UserId == userId);
            default: throw new ArgumentOutOfRangeException(nameof(area));
        }
    }

    public IQueryable<CardTransaction> Filter(IQueryable<CardTransaction> q, CardArea area, TransactionListQuery f)
    {
        if (f.From is { } from) { var x = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); q = q.Where(t => t.TransactionDate >= x); }
        if (f.To is { } to) { var x = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); q = q.Where(t => t.TransactionDate < x); }
        if (area == CardArea.Admin && f.CompanyId is { } c) q = q.Where(t => t.CompanyId == c);
        if (area != CardArea.Personal && f.UserId is { } u) q = q.Where(t => t.UserId == u);
        if (f.CardId is { } card) q = q.Where(t => t.BenefitCardId == card);
        if (f.Type is { } type) q = q.Where(t => t.TransactionType == type);
        if (f.Status is { } st) q = q.Where(t => t.Status == st);
        if (f.MinAmount is { } min) q = q.Where(t => t.Amount >= min);
        if (f.MaxAmount is { } max) q = q.Where(t => t.Amount <= max);
        if (Paging.CleanSearch(f.Search) is { } s) q = q.Where(t => t.ReferenceNumber.Contains(s) || (t.MerchantName != null && t.MerchantName.Contains(s)));
        return q;
    }

    /// <summary>Names are looked up through filter-free subqueries so history stays readable after reassignment;
    /// the row set itself is already restricted by the scoped/filtered source.</summary>
    public IQueryable<TransactionDto> Project(IQueryable<CardTransaction> source, CardArea area)
    {
        var showUser = area != CardArea.Personal;
        return source.Select(t => new TransactionDto(
            t.Id, t.BenefitCardId, t.CardSerialMasked, t.CompanyId,
            db.Companies.IgnoreQueryFilters().Where(c => c.Id == t.CompanyId).Select(c => c.Name).FirstOrDefault(),
            t.UserId,
            showUser ? db.Users.IgnoreQueryFilters().Where(u => u.Id == t.UserId).Select(u => u.FullName).FirstOrDefault() : null,
            t.Amount, t.TransactionType, t.Status, t.TransactionDate, t.MerchantName, t.ReferenceNumber, t.Source, t.IsSimulated,
            t.CorrectsTransactionId, t.CreatedAt));
    }

    public async Task<PagedResult<TransactionDto>> ListAsync(CardArea area, TransactionListQuery q, CancellationToken ct) =>
        await Project(Filter(Scoped(area), area, q).ApplySort(q.Sort, q.Order, Sorts, "transactionDate"), area).ToPagedAsync(q, ct);

    public async Task<TransactionDto> GetAsync(CardArea area, Guid id, CancellationToken ct) =>
        await Project(Scoped(area).Where(t => t.Id == id), area).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("transaction", id);
}
