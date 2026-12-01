using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts.Auth;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Authentication;

public sealed record ResolvedPrincipal(
    Guid UserId, Guid SessionId, bool IsSystemAdmin, IReadOnlyList<string> SystemRoles, IReadOnlySet<string> Permissions,
    Guid? CompanyId, Guid? MembershipId, string? CompanyRoleCode);

/// <summary>
/// Single source of truth for "who is this caller and what can they do". Runs on every authenticated request.
/// All lookups ignore tenant query filters on purpose: this IS the code that establishes the tenant scope.
/// </summary>
public sealed class PrincipalResolver(IAppDbContext db, TimeProvider clock)
{
    public async Task<ResolvedPrincipal?> ResolveAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var session = await db.UserSessions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.Id == sessionId && s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .Select(s => new { s.SelectedCompanyId, s.LastSeenAt, UserActive = s.User.IsActive })
            .FirstOrDefaultAsync(ct);
        if (session is null || !session.UserActive) return null;

        if (now - session.LastSeenAt > TimeSpan.FromMinutes(5))
            await db.UserSessions.IgnoreQueryFilters().Where(s => s.Id == sessionId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, now), ct);

        var systemRoles = await db.UserSystemRoles.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.UserId == userId && r.Role.Scope == RoleScope.System)
            .Select(r => new { r.Role.Code, Perms = r.Role.Permissions.Select(p => p.Permission.Code) })
            .ToListAsync(ct);

        var perms = new HashSet<string>(Permissions.PersonalBaseline, StringComparer.Ordinal);
        foreach (var r in systemRoles) perms.UnionWith(r.Perms);

        Guid? companyId = null, membershipId = null;
        string? roleCode = null;
        if (session.SelectedCompanyId is { } selected)
        {
            var membership = await LoadEffectiveMembershipAsync(userId, selected, ct);
            if (membership is not null)
            {
                companyId = selected;
                membershipId = membership.Value.MembershipId;
                roleCode = membership.Value.RoleCode;
                perms.UnionWith(membership.Value.Permissions);
            }
        }

        return new ResolvedPrincipal(userId, sessionId, systemRoles.Any(r => r.Code == RoleCodes.SystemAdmin),
            systemRoles.Select(r => r.Code).ToList(), perms, companyId, membershipId, roleCode);
    }

    /// <summary>Active + date-effective membership in an active company, with role permissions and explicit grants.</summary>
    public async Task<(Guid MembershipId, string RoleCode, IReadOnlyList<string> Permissions)?> LoadEffectiveMembershipAsync(Guid userId, Guid companyId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var m = await db.CompanyMemberships.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive && x.Company.IsActive
                        && x.StartDate <= today && (x.EndDate == null || x.EndDate >= today)
                        && x.Role.Scope == RoleScope.Company)
            .Select(x => new
            {
                x.Id,
                x.Role.Code,
                RolePerms = x.Role.Permissions.Select(p => p.Permission.Code),
                Grants = x.PermissionGrants.Select(g => g.Permission.Code),
            })
            .FirstOrDefaultAsync(ct);
        if (m is null) return null;
        var perms = m.RolePerms.Concat(m.Grants).Where(p => p.StartsWith("company.", StringComparison.Ordinal)).Distinct().ToList();
        return (m.Id, m.Code, perms);
    }

    /// <summary>Companies the user may open the company panel for (effective membership whose permissions include the dashboard).</summary>
    public async Task<IReadOnlyList<CompanyContextDto>> AvailableCompaniesAsync(Guid userId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return await db.CompanyMemberships.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.UserId == userId && x.IsActive && x.Company.IsActive
                        && x.StartDate <= today && (x.EndDate == null || x.EndDate >= today)
                        && x.Role.Scope == RoleScope.Company
                        && (x.Role.Permissions.Any(p => p.Permission.Code == Permissions.CompanyDashboardRead)
                            || x.PermissionGrants.Any(g => g.Permission.Code == Permissions.CompanyDashboardRead)))
            .OrderBy(x => x.Company.Name)
            .Select(x => new CompanyContextDto(x.CompanyId, x.Company.Name, x.Role.Code, x.Role.Name))
            .ToListAsync(ct);
    }
}
