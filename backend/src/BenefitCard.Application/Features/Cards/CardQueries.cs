using System.Linq.Expressions;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Cards;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Rules;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Cards;

/// <summary>Which panel is asking. Determines both the explicit row predicate and how much of the card is revealed.</summary>
public enum CardArea { Admin, Company, Personal }

/// <summary>
/// Read side for cards, shared by the three panels. Every query applies an explicit area predicate derived
/// from the server-resolved request context, IN ADDITION to the EF global tenant filter (defense in depth).
/// </summary>
public sealed class CardQueries(IAppDbContext db, IRequestContext ctx)
{
    private static readonly Dictionary<string, Expression<Func<Card, object?>>> Sorts = new()
    {
        ["createdAt"] = c => c.CreatedAt,
        ["expirationDate"] = c => c.ExpirationDate,
        ["status"] = c => c.Status,
        ["balance"] = c => c.Balance,
        ["holderName"] = c => c.AssignedUser != null ? c.AssignedUser.FullName : null,
        ["companyName"] = c => c.Company != null ? c.Company.Name : null,
        ["serial"] = c => c.SerialNumber,
    };

    public IQueryable<Card> Scoped(CardArea area)
    {
        var q = db.Cards.AsNoTracking();
        switch (area)
        {
            case CardArea.Admin:
                return q;
            case CardArea.Company:
                var companyId = ctx.RequireCompanyId();
                return q.Where(c => c.CompanyId == companyId);
            case CardArea.Personal:
                var userId = ctx.RequireUserId();
                return q.Where(c => c.AssignedUserId == userId);
            default:
                throw new ArgumentOutOfRangeException(nameof(area));
        }
    }

    public IQueryable<CardListItemDto> ProjectList(IQueryable<Card> source, bool revealSerial) => source.Select(c => new CardListItemDto(
        c.Id,
        revealSerial ? c.SerialNumber : null,
        c.SerialNumber.Substring(0, 4) + " •••• •••• " + c.SerialNumber.Substring(12, 4),
        c.Status, c.CompanyId, c.Company != null ? c.Company.Name : null,
        c.AssignedUserId, c.AssignedUser != null ? c.AssignedUser.FullName : null, c.AssignedUser != null ? c.AssignedUser.Mobile : null,
        c.ExpirationDate, c.Balance, c.BalanceUpdatedAt, c.IsBalanceSimulated, c.Label, c.CreatedAt));

    public async Task<PagedResult<CardListItemDto>> ListAsync(CardArea area, CardListQuery q, CancellationToken ct)
    {
        var query = Filter(Scoped(area), area, q);
        return await ProjectList(query.ApplySort(q.Sort, q.Order, Sorts, "createdAt"), area == CardArea.Admin).ToPagedAsync(q, ct);
    }

    public IQueryable<Card> Filter(IQueryable<Card> query, CardArea area, CardListQuery q)
    {
        if (q.Status is { } s) query = query.Where(c => c.Status == s);
        // Company filter is only honored for admins; company/personal areas are already pinned to their scope.
        if (area == CardArea.Admin && q.CompanyId is { } cid) query = query.Where(c => c.CompanyId == cid);
        if (area != CardArea.Personal && q.UserId is { } uid) query = query.Where(c => c.AssignedUserId == uid);
        if (q.Assigned is { } a) query = a ? query.Where(c => c.AssignedUserId != null) : query.Where(c => c.AssignedUserId == null);
        if (q.ExpiresFrom is { } ef) query = query.Where(c => c.ExpirationDate >= ef);
        if (q.ExpiresTo is { } et) query = query.Where(c => c.ExpirationDate <= et);
        if (area == CardArea.Admin && q.BatchId is { } b) query = query.Where(c => c.BatchId == b);
        if (Paging.CleanSearch(q.Search) is { } search)
        {
            var digits = new string(search.Where(char.IsAsciiDigit).ToArray());
            query = area == CardArea.Admin
                ? query.Where(c => c.SerialNumber.Contains(digits.Length > 0 ? digits : search) || (c.AssignedUser != null && (c.AssignedUser.FullName.Contains(search) || c.AssignedUser.Mobile.Contains(search))) || (c.Company != null && c.Company.Name.Contains(search)) || (c.Label != null && c.Label.Contains(search)))
                // Non-admins may only search by the visible last 4 digits, never probe full serials.
                : query.Where(c => (digits.Length == 4 && c.SerialNumber.EndsWith(digits)) || (c.AssignedUser != null && (c.AssignedUser.FullName.Contains(search) || c.AssignedUser.Mobile.Contains(search))) || (c.Label != null && c.Label.Contains(search)));
        }
        return query;
    }

    public async Task<CardDetailDto> GetAsync(CardArea area, Guid id, CancellationToken ct)
    {
        var c = await Scoped(area).Where(x => x.Id == id).Select(x => new
            {
                Card = x,
                CompanyName = x.Company != null ? x.Company.Name : null,
                HolderName = x.AssignedUser != null ? x.AssignedUser.FullName : null,
                HolderMobile = x.AssignedUser != null ? x.AssignedUser.Mobile : null,
            })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("card", id);

        var scopeCompany = ctx.CompanyId;
        var isAdminArea = area == CardArea.Admin;
        var history = area == CardArea.Personal ? [] : await db.CardAssignmentHistory.AsNoTracking()
            .Where(h => h.CardId == id && (isAdminArea || h.CompanyId == scopeCompany))
            .OrderByDescending(h => h.CreatedAt).Take(50)
            .Select(h => new CardAssignmentDto(h.Id, h.Action, h.CompanyId,
                db.Companies.IgnoreQueryFilters().Where(x => x.Id == h.CompanyId).Select(x => x.Name).FirstOrDefault(),
                h.UserId, db.Users.IgnoreQueryFilters().Where(u => u.Id == h.UserId).Select(u => u.FullName).FirstOrDefault(),
                db.Users.IgnoreQueryFilters().Where(u => u.Id == h.ActorUserId).Select(u => u.FullName).FirstOrDefault(),
                h.Reason, h.CreatedAt))
            .ToListAsync(ct);

        var card = c.Card;
        var admin = area == CardArea.Admin;
        return new CardDetailDto(card.Id, admin ? card.SerialNumber : null, CardSerial.Mask(card.SerialNumber), card.CardNumberMasked,
            card.Status, admin ? CardStatusRules.NextStatuses(card.Status) : [],
            card.CompanyId, c.CompanyName, card.AssignedUserId, c.HolderName, area == CardArea.Personal ? null : c.HolderMobile,
            card.ExpirationDate, card.Balance, card.BalanceUpdatedAt, card.BalanceSource, card.IsBalanceSimulated,
            card.Label, admin ? card.BatchId : null, card.ActivatedAt, card.CreatedAt, card.UpdatedAt, history,
            admin ? RowVersions.Encode(card.RowVersion) : null);
    }
}
