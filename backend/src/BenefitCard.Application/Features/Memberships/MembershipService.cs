using System.Linq.Expressions;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Memberships;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Memberships;

public sealed class MembershipService(IAppDbContext db, IAuditLogger audit, IRequestContext ctx, TimeProvider clock)
{
    private Dictionary<string, Expression<Func<CompanyMembership, object?>>> Sorts => new()
    {
        ["name"] = m => m.User.FullName,
        ["createdAt"] = m => m.CreatedAt,
        ["role"] = m => m.Role.Code,
        ["startDate"] = m => m.StartDate,
        ["cardCount"] = m => db.Cards.Count(c => c.CompanyId == m.CompanyId && c.AssignedUserId == m.UserId),
        ["isActive"] = m => m.IsActive,
    };

    /// <summary>Projection shared by admin and company panels. Tenant filters on CompanyMemberships/Cards apply.</summary>
    public IQueryable<MembershipDto> Project(IQueryable<CompanyMembership> source) => source.Select(m => new MembershipDto(
        m.Id, m.UserId, m.User.FullName, m.User.Mobile, m.User.IsActive,
        m.CompanyId, m.Company.Name, m.Role.Code, m.Role.Name,
        m.IsActive, m.StartDate, m.EndDate, m.EmployeeCode, m.JobTitle,
        m.PermissionGrants.Select(g => g.Permission.Code).ToList(),
        db.Cards.Count(c => c.CompanyId == m.CompanyId && c.AssignedUserId == m.UserId),
        m.CreatedAt, Convert.ToBase64String(m.RowVersion)));

    public async Task<PagedResult<MembershipDto>> ListAsync(Guid companyId, MemberListQuery q, CancellationToken ct)
    {
        var query = db.CompanyMemberships.AsNoTracking().Where(m => m.CompanyId == companyId);
        if (q.IsActive is { } a) query = query.Where(m => m.IsActive == a);
        if (!string.IsNullOrWhiteSpace(q.RoleCode)) query = query.Where(m => m.Role.Code == q.RoleCode);
        if (Paging.CleanSearch(q.Search) is { } s)
            query = query.Where(m => m.User.FullName.Contains(s) || m.User.Mobile.Contains(s) || (m.EmployeeCode != null && m.EmployeeCode.Contains(s)) || (m.User.NationalCode != null && m.User.NationalCode.Contains(s)));
        return await Project(query.ApplySort(q.Sort, q.Order, Sorts, "createdAt")).ToPagedAsync(q, ct);
    }

    public async Task<MembershipDto> GetAsync(Guid companyId, Guid membershipId, CancellationToken ct) =>
        await Project(db.CompanyMemberships.AsNoTracking().Where(m => m.Id == membershipId && m.CompanyId == companyId)).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("membership", membershipId);

    public async Task<MembershipDto> AddAsync(Guid companyId, AddMemberRequest req, CancellationToken ct)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == companyId, ct) ?? throw new NotFoundException("company", companyId);
        if (!company.IsActive) throw new ConflictException("COMPANY_INACTIVE", "شرکت غیرفعال است.");
        var role = await ResolveCompanyRoleAsync(req.RoleCode, ct);
        var grants = await ResolveGrantsAsync(req.ExtraPermissions, ct);

        var membershipId = await db.InTransactionAsync(async tx =>
        {
            User user;
            if (req.UserId is { } uid)
                user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, tx) ?? throw new NotFoundException("user", uid);
            else
            {
                var mobile = MobileNumber.Normalize(req.Mobile ?? "");
                user = await db.Users.FirstOrDefaultAsync(u => u.Mobile == mobile, tx) ?? CreateUser(mobile, req.FullName, req.NationalCode, companyId);
            }
            if (!user.IsActive) throw new ConflictException("USER_INACTIVE", "کاربر غیرفعال است.");

            if (await db.CompanyMemberships.AnyAsync(m => m.UserId == user.Id && m.CompanyId == companyId && m.IsActive, tx))
                throw new ConflictException("DUPLICATE_MEMBERSHIP", "این کاربر در حال حاضر عضو فعال این شرکت است.");

            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            var membership = CompanyMembership.Create(user.Id, companyId, role.Id, req.StartDate ?? today, req.EmployeeCode, req.JobTitle);
            db.CompanyMemberships.Add(membership);
            foreach (var p in grants)
                db.MembershipPermissionGrants.Add(new MembershipPermissionGrant { MembershipId = membership.Id, PermissionId = p.Id, GrantedAt = clock.GetUtcNow(), GrantedByUserId = ctx.UserId });

            audit.Add("membership.created", "CompanyMembership", membership.Id, companyId, null,
                new { userId = user.Id, role = role.Code, grants = grants.Select(g => g.Code), membership.StartDate });
            await db.SaveChangesAsync(tx);
            return membership.Id;
        }, ct);
        return await GetAsync(companyId, membershipId, ct);
    }

    public async Task<MembershipDto> UpdateAsync(Guid companyId, Guid membershipId, UpdateMemberRequest req, CancellationToken ct)
    {
        var m = await db.CompanyMemberships.Include(x => x.Role).Include(x => x.PermissionGrants).ThenInclude(g => g.Permission)
                    .FirstOrDefaultAsync(x => x.Id == membershipId && x.CompanyId == companyId, ct)
                ?? throw new NotFoundException("membership", membershipId);
        db.SetOriginalRowVersion(m, RowVersions.Decode(req.RowVersion));

        var role = await ResolveCompanyRoleAsync(req.RoleCode, ct);
        var grants = await ResolveGrantsAsync(req.ExtraPermissions, ct);
        if (req.EndDate is { } end && end < m.StartDate) throw new AppValidationException("endDate", "تاریخ پایان نباید قبل از تاریخ شروع باشد.");

        var old = new { role = m.Role.Code, m.EmployeeCode, m.JobTitle, m.EndDate, grants = m.PermissionGrants.Select(g => g.Permission.Code).ToList() };
        m.Update(role.Id, req.EmployeeCode, req.JobTitle, req.EndDate);

        var wanted = grants.Select(g => g.Id).ToHashSet();
        foreach (var g in m.PermissionGrants.Where(g => !wanted.Contains(g.PermissionId)).ToList()) m.PermissionGrants.Remove(g);
        foreach (var p in grants.Where(p => m.PermissionGrants.All(g => g.PermissionId != p.Id)))
            m.PermissionGrants.Add(new MembershipPermissionGrant { MembershipId = m.Id, PermissionId = p.Id, GrantedAt = clock.GetUtcNow(), GrantedByUserId = ctx.UserId });

        var newValues = new { role = role.Code, m.EmployeeCode, m.JobTitle, m.EndDate, grants = grants.Select(g => g.Code).ToList() };
        audit.Add(old.role != role.Code ? "membership.role.changed" : "membership.updated", "CompanyMembership", m.Id, companyId, old, newValues);
        await db.SaveChangesAsync(ct);
        return await GetAsync(companyId, membershipId, ct);
    }

    public async Task<MembershipDto> SetStatusAsync(Guid companyId, Guid membershipId, SetStatusRequest req, CancellationToken ct)
    {
        var m = await db.CompanyMemberships.FirstOrDefaultAsync(x => x.Id == membershipId && x.CompanyId == companyId, ct)
                ?? throw new NotFoundException("membership", membershipId);
        if (m.IsActive == req.IsActive) return await GetAsync(companyId, membershipId, ct);

        if (req.IsActive)
        {
            if (await db.CompanyMemberships.AnyAsync(x => x.UserId == m.UserId && x.CompanyId == companyId && x.IsActive && x.Id != m.Id, ct))
                throw new ConflictException("DUPLICATE_MEMBERSHIP", "کاربر عضویت فعال دیگری در این شرکت دارد.");
            m.Reactivate();
        }
        else m.Deactivate(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));

        audit.Add(req.IsActive ? "membership.activated" : "membership.deactivated", "CompanyMembership", m.Id, companyId,
            new { isActive = !req.IsActive }, new { isActive = req.IsActive }, details: req.Reason);
        await db.SaveChangesAsync(ct);
        return await GetAsync(companyId, membershipId, ct);
    }

    private User CreateUser(string mobile, string? fullName, string? nationalCode, Guid companyId)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new AppValidationException("fullName", "نام کاربر جدید الزامی است.");
        var user = User.Create(mobile, fullName, nationalCode);
        db.Users.Add(user);
        audit.Add("user.created", "User", user.Id, companyId, null, new { mobile = MobileNumber.Mask(mobile), user.FullName });
        return user;
    }

    private async Task<Role> ResolveCompanyRoleAsync(string code, CancellationToken ct) =>
        await db.Roles.FirstOrDefaultAsync(r => r.Code == code && r.Scope == RoleScope.Company, ct)
        ?? throw new AppValidationException("roleCode", "نقش نامعتبر است.");

    /// <summary>Only company-scoped permissions can be granted to a membership — never system permissions (no escalation).</summary>
    private async Task<List<Permission>> ResolveGrantsAsync(IReadOnlyList<string>? codes, CancellationToken ct)
    {
        if (codes is null || codes.Count == 0) return [];
        var distinct = codes.Distinct().ToList();
        var perms = await db.Permissions.Where(p => distinct.Contains(p.Code) && p.Scope == RoleScope.Company).ToListAsync(ct);
        if (perms.Count != distinct.Count)
            throw new AppValidationException("extraPermissions", "فقط مجوزهای سطح شرکت قابل اعطا هستند.");
        return perms;
    }
}
