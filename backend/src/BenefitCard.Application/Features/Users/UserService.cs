using System.Linq.Expressions;
using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Memberships;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Audit;
using BenefitCard.Contracts.Users;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Users;

public sealed class UserService(
    IAppDbContext db, IAuditLogger audit, IRequestContext ctx, AuthService auth,
    MembershipService memberships, CardQueries cards, TimeProvider clock)
{
    private Dictionary<string, Expression<Func<User, object?>>> Sorts => new()
    {
        ["fullName"] = u => u.FullName,
        ["mobile"] = u => u.Mobile,
        ["createdAt"] = u => u.CreatedAt,
        ["lastLoginAt"] = u => u.LastLoginAt,
        ["cardCount"] = u => db.Cards.Count(k => k.AssignedUserId == u.Id),
        ["isActive"] = u => u.IsActive,
    };

    public async Task<PagedResult<UserListItemDto>> ListAsync(UserListQuery q, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (q.IsActive is { } a) query = query.Where(u => u.IsActive == a);
        if (q.CompanyId is { } c) query = query.Where(u => u.Memberships.Any(m => m.CompanyId == c && m.IsActive));
        if (q.IsSystemAdmin is { } adm) query = query.Where(u => u.SystemRoles.Any() == adm);
        if (Paging.CleanSearch(q.Search) is { } s)
            query = query.Where(u => u.FullName.Contains(s) || u.Mobile.Contains(s) || (u.NationalCode != null && u.NationalCode.Contains(s)));

        return await query.ApplySort(q.Sort, q.Order, Sorts, "createdAt").Select(u => new UserListItemDto(
                u.Id, u.Mobile, u.FullName, u.NationalCode, u.IsActive, u.SystemRoles.Any(),
                u.Memberships.Count(m => m.IsActive), db.Cards.Count(k => k.AssignedUserId == u.Id),
                u.LastLoginAt, u.CreatedAt))
            .ToPagedAsync(q, ct);
    }

    public async Task<UserDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Where(x => x.Id == id)
                    .Select(x => new { x, Roles = x.SystemRoles.Select(r => r.Role.Code).ToList() })
                    .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("user", id);
        var ms = await memberships.Project(db.CompanyMemberships.AsNoTracking().Where(m => m.UserId == id)
            .OrderByDescending(m => m.IsActive).ThenBy(m => m.Company.Name)).ToListAsync(ct);
        var userCards = await cards.ProjectList(db.Cards.AsNoTracking().Where(c => c.AssignedUserId == id)
            .OrderByDescending(c => c.CreatedAt).Take(100), revealSerial: true).ToListAsync(ct);
        return new UserDetailDto(u.x.Id, u.x.Mobile, u.x.FullName, u.x.NationalCode, u.x.Email, u.x.IsActive, u.Roles, ms, userCards,
            u.x.LastLoginAt, u.x.CreatedAt, u.x.UpdatedAt, RowVersions.Encode(u.x.RowVersion));
    }

    public async Task<UserDetailDto> CreateAsync(CreateUserRequest req, CancellationToken ct)
    {
        var mobile = MobileNumber.Normalize(req.Mobile);
        if (await db.Users.AnyAsync(u => u.Mobile == mobile, ct))
            throw new ConflictException("DUPLICATE_MOBILE", "کاربری با این شماره موبایل وجود دارد.", [new("mobile", "duplicate")]);
        var user = User.Create(mobile, req.FullName, req.NationalCode, req.Email);
        db.Users.Add(user);
        audit.Add("user.created", "User", user.Id, null, null, new { mobile = MobileNumber.Mask(mobile), user.FullName });
        await db.SaveChangesAsync(ct);
        return await GetAsync(user.Id, ct);
    }

    public async Task<UserDetailDto> UpdateAsync(Guid id, UpdateUserRequest req, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("user", id);
        db.SetOriginalRowVersion(user, RowVersions.Decode(req.RowVersion));
        var mobile = MobileNumber.Normalize(req.Mobile);
        if (mobile != user.Mobile && await db.Users.AnyAsync(u => u.Mobile == mobile && u.Id != id, ct))
            throw new ConflictException("DUPLICATE_MOBILE", "کاربری با این شماره موبایل وجود دارد.", [new("mobile", "duplicate")]);

        var old = new { mobile = MobileNumber.Mask(user.Mobile), user.FullName, user.NationalCode, user.Email };
        var mobileChanged = mobile != user.Mobile;
        user.ChangeMobile(mobile);
        user.UpdateProfile(req.FullName, req.NationalCode, req.Email);
        audit.Add("user.updated", "User", id, null, old, new { mobile = MobileNumber.Mask(user.Mobile), user.FullName, user.NationalCode, user.Email });
        await db.SaveChangesAsync(ct);
        // A changed login identifier invalidates existing sessions.
        if (mobileChanged) await auth.RevokeAllSessionsAsync(id, "mobile-changed", ct);
        return await GetAsync(id, ct);
    }

    public async Task<UserDetailDto> SetStatusAsync(Guid id, SetStatusRequest req, CancellationToken ct)
    {
        if (!req.IsActive && id == ctx.UserId) throw new ConflictException("SELF_DEACTIVATION", "نمی‌توانید حساب خودتان را غیرفعال کنید.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("user", id);
        if (user.IsActive != req.IsActive)
        {
            user.SetActive(req.IsActive);
            audit.Add(req.IsActive ? "user.activated" : "user.deactivated", "User", id, null,
                new { isActive = !req.IsActive }, new { isActive = req.IsActive }, details: req.Reason);
            await db.SaveChangesAsync(ct);
            if (!req.IsActive) await auth.RevokeAllSessionsAsync(id, "user-deactivated", ct);
        }
        return await GetAsync(id, ct);
    }

    /// <summary>Replaces the user's system roles. Guards against removing the last system administrator / self-demotion.</summary>
    public async Task<UserDetailDto> SetSystemRolesAsync(Guid id, SetSystemRolesRequest req, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.SystemRoles).ThenInclude(r => r.Role).FirstOrDefaultAsync(u => u.Id == id, ct)
                   ?? throw new NotFoundException("user", id);
        var codes = req.RoleCodes.Distinct().ToList();
        var roles = await db.Roles.Where(r => codes.Contains(r.Code) && r.Scope == RoleScope.System).ToListAsync(ct);
        if (roles.Count != codes.Count) throw new AppValidationException("roleCodes", "فقط نقش‌های سطح سیستم قابل اعطا هستند.");

        var old = user.SystemRoles.Select(r => r.Role.Code).ToList();
        var removingAdmin = old.Contains(RoleCodes.SystemAdmin) && !codes.Contains(RoleCodes.SystemAdmin);
        if (removingAdmin)
        {
            if (id == ctx.UserId) throw new ConflictException("SELF_DEMOTION", "نمی‌توانید نقش مدیر سیستم را از خودتان بگیرید.");
            var admins = await db.UserSystemRoles.CountAsync(r => r.Role.Code == RoleCodes.SystemAdmin && r.User.IsActive, ct);
            if (admins <= 1) throw new ConflictException("LAST_ADMIN", "حداقل یک مدیر سیستم فعال باید وجود داشته باشد.");
        }
        if (codes.Count > 0 && !user.IsActive) throw new ConflictException("USER_INACTIVE", "کاربر غیرفعال است.");

        foreach (var r in user.SystemRoles.Where(r => !codes.Contains(r.Role.Code)).ToList()) user.SystemRoles.Remove(r);
        foreach (var r in roles.Where(r => user.SystemRoles.All(x => x.RoleId != r.Id)))
            user.SystemRoles.Add(new UserSystemRole { UserId = id, RoleId = r.Id, GrantedAt = clock.GetUtcNow(), GrantedByUserId = ctx.UserId });

        audit.Add("user.system-roles.changed", "User", id, null, new { roles = old }, new { roles = codes });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PagedResult<AuditLogDto>> ActivityAsync(Guid id, PageQuery q, CancellationToken ct)
    {
        var idStr = id.ToString();
        var query = db.AuditLogs.AsNoTracking().Where(a => a.ActorUserId == id || (a.EntityType == "User" && a.EntityId == idStr));
        return await Audit.AuditQueryService.Project(db, query.OrderByDescending(a => a.Id)).ToPagedAsync(q, ct);
    }

    /// <summary>Searchable picker source. With <paramref name="id"/> it resolves that one item (also if inactive) so a UI can label a pre-selected value.</summary>
    public async Task<IReadOnlyList<LookupItem>> LookupAsync(string? search, Guid? companyId, CancellationToken ct, Guid? id = null)
    {
        if (id is { } one)
            return (await db.Users.AsNoTracking().Where(u => u.Id == one).Select(u => new { u.Id, Label = u.FullName, Hint = u.Mobile }).ToListAsync(ct)).Select(x => new LookupItem(x.Id.ToString(), x.Label, x.Hint)).ToList();
        var query = db.Users.AsNoTracking().Where(u => u.IsActive);
        if (companyId is { } c) query = query.Where(u => u.Memberships.Any(m => m.CompanyId == c && m.IsActive));
        if (Paging.CleanSearch(search) is { } s) query = query.Where(u => u.FullName.Contains(s) || u.Mobile.Contains(s) || (u.NationalCode != null && u.NationalCode.Contains(s)));
        return (await query.OrderBy(u => u.FullName).Take(20).Select(u => new { u.Id, Label = u.FullName, Hint = u.Mobile }).ToListAsync(ct)).Select(x => new LookupItem(x.Id.ToString(), x.Label, x.Hint)).ToList();
    }
}
