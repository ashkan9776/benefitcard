using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts.Settings;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Users;

/// <summary>Self-service profile. Identity always comes from the request context — never from a client-supplied id.
/// Mobile (the login identifier) can only be changed by an administrator.</summary>
public sealed class ProfileService(IAppDbContext db, IRequestContext ctx, IAuditLogger audit)
{
    public async Task<ProfileDto> GetAsync(CancellationToken ct)
    {
        var id = ctx.RequireUserId();
        return await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == id)
            .Select(u => new ProfileDto(u.Id, u.Mobile, u.FullName, u.NationalCode, u.Email, u.CreatedAt)).FirstAsync(ct);
    }

    public async Task<ProfileDto> UpdateAsync(UpdateProfileRequest req, CancellationToken ct)
    {
        var id = ctx.RequireUserId();
        var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Id == id, ct);
        var old = new { user.FullName, user.Email };
        user.UpdateProfile(req.FullName, user.NationalCode, req.Email);
        audit.Add("profile.updated", "User", id, null, old, new { user.FullName, user.Email });
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }
}
