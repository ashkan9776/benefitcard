using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Audit;
using BenefitCard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Audit;

public sealed class AuditQueryService(IAppDbContext db)
{
    public static IQueryable<AuditLogDto> Project(IAppDbContext db, IQueryable<AuditLog> source) => source.Select(a => new AuditLogDto(
        a.Id, a.ActorUserId,
        db.Users.IgnoreQueryFilters().Where(u => u.Id == a.ActorUserId).Select(u => u.FullName).FirstOrDefault(),
        a.Action, a.EntityType, a.EntityId, a.CompanyId,
        db.Companies.IgnoreQueryFilters().Where(c => c.Id == a.CompanyId).Select(c => c.Name).FirstOrDefault(),
        a.RequestId, a.IpAddress, a.UserAgent, a.OldValues, a.NewValues, a.Result, a.Details, a.CreatedAt));

    public IQueryable<AuditLog> Filter(AuditListQuery q)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (q.From is { } f) { var x = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); query = query.Where(a => a.CreatedAt >= x); }
        if (q.To is { } t) { var x = new DateTimeOffset(t.AddDays(1).ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); query = query.Where(a => a.CreatedAt < x); }
        if (q.ActorUserId is { } actor) query = query.Where(a => a.ActorUserId == actor);
        if (!string.IsNullOrWhiteSpace(q.Action)) query = query.Where(a => a.Action.StartsWith(q.Action));
        if (!string.IsNullOrWhiteSpace(q.EntityType)) query = query.Where(a => a.EntityType == q.EntityType);
        if (!string.IsNullOrWhiteSpace(q.EntityId)) query = query.Where(a => a.EntityId == q.EntityId);
        if (q.CompanyId is { } c) query = query.Where(a => a.CompanyId == c);
        if (q.Result is { } r) query = query.Where(a => a.Result == r);
        if (Paging.CleanSearch(q.Search) is { } s) query = query.Where(a => a.Action.Contains(s) || (a.EntityId != null && a.EntityId.Contains(s)) || (a.IpAddress != null && a.IpAddress.Contains(s)) || (a.RequestId != null && a.RequestId.Contains(s)));
        return query;
    }

    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditListQuery q, CancellationToken ct) =>
        await Project(db, Filter(q).OrderByDescending(a => a.Id)).ToPagedAsync(q, ct);

    public async Task<AuditLogDto> GetAsync(long id, CancellationToken ct) =>
        await Project(db, db.AuditLogs.AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("audit", id);

    public async Task<IReadOnlyList<string>> ActionsAsync(CancellationToken ct) =>
        await db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).Take(500).ToListAsync(ct);
}
