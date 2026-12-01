using System.Linq.Expressions;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Companies;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Companies;

/// <summary>System-admin company management. Companies are deactivated, never deleted.</summary>
public sealed class CompanyService(IAppDbContext db, IAuditLogger audit, TimeProvider clock)
{
    // Sorting is applied to the entity before projection (EF cannot order by members of constructor-projected records).
    private Dictionary<string, Expression<Func<Company, object?>>> Sorts => new()
    {
        ["name"] = c => c.Name,
        ["createdAt"] = c => c.CreatedAt,
        ["nationalId"] = c => c.NationalId,
        ["cardCount"] = c => db.Cards.Count(k => k.CompanyId == c.Id),
        ["memberCount"] = c => c.Memberships.Count(m => m.IsActive),
        ["isActive"] = c => c.IsActive,
    };

    public async Task<PagedResult<CompanyListItemDto>> ListAsync(CompanyListQuery q, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking().AsQueryable();
        if (q.CompanyType is { } t) query = query.Where(c => c.CompanyType == t);
        if (q.IsActive is { } a) query = query.Where(c => c.IsActive == a);
        if (Paging.CleanSearch(q.Search) is { } s)
            query = query.Where(c => c.Name.Contains(s) || c.NationalId.Contains(s) || c.Mobile.Contains(s) || (c.Owner != null && c.Owner.FullName.Contains(s)));

        return await query.ApplySort(q.Sort, q.Order, Sorts, "createdAt").Select(c => new CompanyListItemDto(
                c.Id, c.CompanyType, c.Name, c.NationalId, c.RegistrationNumber,
                c.OwnerUserId, c.Owner != null ? c.Owner.FullName : null, c.Owner != null ? c.Owner.Mobile : null, c.Mobile,
                db.Cards.Count(k => k.CompanyId == c.Id),
                c.Memberships.Count(m => m.IsActive),
                c.IsActive, c.CreatedAt))
            .ToPagedAsync(q, ct);
    }

    public async Task<CompanyDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var dto = await db.Companies.AsNoTracking().Where(c => c.Id == id).Select(c => new CompanyDetailDto(
                c.Id, c.CompanyType, c.Name, c.NationalId, c.RegistrationNumber,
                c.OwnerUserId, c.Owner != null ? c.Owner.FullName : null, c.Owner != null ? c.Owner.Mobile : null, c.Mobile, c.Address,
                c.IsActive,
                db.Cards.Count(k => k.CompanyId == c.Id),
                db.Cards.Count(k => k.CompanyId == c.Id && k.Status == CardStatus.Active),
                c.Memberships.Count(),
                c.Memberships.Count(m => m.IsActive),
                c.CreatedAt, c.UpdatedAt, Convert.ToBase64String(c.RowVersion)))
            .FirstOrDefaultAsync(ct);
        return dto ?? throw new NotFoundException("company", id);
    }

    public async Task<CompanyDetailDto> CreateAsync(CreateCompanyRequest req, CancellationToken ct)
    {
        var nationalId = MobileNumber.ToAsciiDigits(req.NationalId.Trim());
        if (await db.Companies.AnyAsync(c => c.NationalId == nationalId, ct))
            throw new ConflictException("DUPLICATE_NATIONAL_ID", "شرکتی با این شناسه ملی قبلاً ثبت شده است.", [new("nationalId", "duplicate")]);

        var roleCode = string.IsNullOrWhiteSpace(req.OwnerRoleCode) ? RoleCodes.CompanyOwner : req.OwnerRoleCode;
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Code == roleCode && r.Scope == RoleScope.Company, ct)
                   ?? throw new AppValidationException("ownerRoleCode", "نقش مدیر شرکت نامعتبر است.");

        var id = await db.InTransactionAsync(async tx =>
        {
            var ownerMobile = MobileNumber.Normalize(req.Owner.Mobile);
            var owner = await db.Users.FirstOrDefaultAsync(u => u.Mobile == ownerMobile, tx);
            var ownerCreated = false;
            if (owner is null)
            {
                owner = User.Create(ownerMobile, req.Owner.FullName, req.Owner.NationalCode);
                db.Users.Add(owner);
                ownerCreated = true;
            }
            else if (!owner.IsActive)
                throw new ConflictException("OWNER_INACTIVE", "کاربر مدیر غیرفعال است. ابتدا کاربر را فعال کنید.");

            var company = Company.Create(req.CompanyType, req.Name, nationalId, req.RegistrationNumber, req.Mobile, req.Address);
            company.SetOwner(owner.Id);
            db.Companies.Add(company);

            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            var membership = CompanyMembership.Create(owner.Id, company.Id, role.Id, today);
            db.CompanyMemberships.Add(membership);

            if (ownerCreated) audit.Add("user.created", "User", owner.Id, company.Id, null, new { mobile = MobileNumber.Mask(owner.Mobile), owner.FullName });
            audit.Add("company.created", "Company", company.Id, company.Id, null, Snapshot(company));
            audit.Add("membership.created", "CompanyMembership", membership.Id, company.Id, null, new { owner.Id, role = role.Code });
            await db.SaveChangesAsync(tx);
            return company.Id;
        }, ct);

        return await GetAsync(id, ct);
    }

    public async Task<CompanyDetailDto> UpdateAsync(Guid id, UpdateCompanyRequest req, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("company", id);
        db.SetOriginalRowVersion(company, RowVersions.Decode(req.RowVersion));

        var nationalId = MobileNumber.ToAsciiDigits(req.NationalId.Trim());
        if (nationalId != company.NationalId && await db.Companies.AnyAsync(c => c.NationalId == nationalId && c.Id != id, ct))
            throw new ConflictException("DUPLICATE_NATIONAL_ID", "شرکتی با این شناسه ملی قبلاً ثبت شده است.", [new("nationalId", "duplicate")]);

        var old = Snapshot(company);
        company.Update(req.CompanyType, req.Name, nationalId, req.RegistrationNumber, req.Mobile, req.Address);
        audit.Add("company.updated", "Company", id, id, old, Snapshot(company));
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CompanyDetailDto> SetStatusAsync(Guid id, SetStatusRequest req, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("company", id);
        if (company.IsActive != req.IsActive)
        {
            company.SetActive(req.IsActive);
            audit.Add(req.IsActive ? "company.activated" : "company.deactivated", "Company", id, id,
                new { isActive = !req.IsActive }, new { isActive = req.IsActive }, details: req.Reason);
            await db.SaveChangesAsync(ct);
        }
        return await GetAsync(id, ct);
    }

    /// <summary>Searchable picker source. With <paramref name="id"/> it resolves that one item (also if inactive) so a UI can label a pre-selected value.</summary>
    public async Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, CancellationToken ct, Guid? id = null)
    {
        if (id is { } one)
            return (await db.Companies.AsNoTracking().Where(c => c.Id == one).Select(c => new { c.Id, Label = c.Name, Hint = c.NationalId }).ToListAsync(ct)).Select(x => new LookupItem(x.Id.ToString(), x.Label, x.Hint)).ToList();
        var query = db.Companies.AsNoTracking().Where(c => c.IsActive);
        if (Paging.CleanSearch(search) is { } s) query = query.Where(c => c.Name.Contains(s) || c.NationalId.Contains(s));
        return (await query.OrderBy(c => c.Name).Take(20).Select(c => new { c.Id, Label = c.Name, Hint = c.NationalId }).ToListAsync(ct)).Select(x => new LookupItem(x.Id.ToString(), x.Label, x.Hint)).ToList();
    }

    private static object Snapshot(Company c) => new { c.CompanyType, c.Name, c.NationalId, c.RegistrationNumber, c.Mobile, c.Address, c.IsActive };
}
