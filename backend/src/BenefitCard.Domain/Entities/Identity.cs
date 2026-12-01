using BenefitCard.Domain.Common;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;

namespace BenefitCard.Domain.Entities;

public class User : Entity, IHasTimestamps, IHasRowVersion
{
    private User() { }

    public string Mobile { get; private set; } = null!;
    public string FullName { get; private set; } = null!;
    public string? NationalCode { get; private set; }
    public string? Email { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset? LastLoginAt { get; private set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<CompanyMembership> Memberships { get; private set; } = new List<CompanyMembership>();
    public ICollection<UserSystemRole> SystemRoles { get; private set; } = new List<UserSystemRole>();

    public static User Create(string mobile, string fullName, string? nationalCode = null, string? email = null) => new()
    {
        Mobile = MobileNumber.Normalize(mobile),
        FullName = fullName.Trim(),
        NationalCode = string.IsNullOrWhiteSpace(nationalCode) ? null : MobileNumber.ToAsciiDigits(nationalCode.Trim()),
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant(),
    };

    public void UpdateProfile(string fullName, string? nationalCode, string? email)
    {
        FullName = fullName.Trim();
        NationalCode = string.IsNullOrWhiteSpace(nationalCode) ? null : MobileNumber.ToAsciiDigits(nationalCode.Trim());
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
    }

    public void ChangeMobile(string mobile) => Mobile = MobileNumber.Normalize(mobile);
    public void SetActive(bool active) => IsActive = active;
    public void RecordLogin(DateTimeOffset at) => LastLoginAt = at;
}

public class Role
{
    public int Id { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public RoleScope Scope { get; set; }
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}

public class Permission
{
    public int Id { get; set; }
    public string Code { get; set; } = null!;
    public string Description { get; set; } = null!;
    public RoleScope Scope { get; set; }
}

public class RolePermission
{
    public int RoleId { get; set; }
    public int PermissionId { get; set; }
    public Role Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}

/// <summary>System-level role grant (e.g. SYSTEM_ADMIN). Independent of any company membership.</summary>
public class UserSystemRole
{
    public Guid UserId { get; set; }
    public int RoleId { get; set; }
    public DateTimeOffset GrantedAt { get; set; }
    public Guid? GrantedByUserId { get; set; }
    public User User { get; set; } = null!;
    public Role Role { get; set; } = null!;
}

public class OtpRequest : Entity
{
    public string Mobile { get; set; } = null!;
    public string CodeHash { get; set; } = null!;
    public OtpPurpose Purpose { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
    /// <summary>Set when superseded by a newer OTP or blocked after too many attempts.</summary>
    public DateTimeOffset? InvalidatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? IpAddress { get; set; }
    /// <summary>False when no active user exists for the mobile; the code is never sent but the row keeps throttling uniform.</summary>
    public bool Delivered { get; set; }

    public bool IsUsable(DateTimeOffset now, int maxAttempts) =>
        ConsumedAt is null && InvalidatedAt is null && ExpiresAt > now && AttemptCount < maxAttempts;
}

/// <summary>
/// An authenticated login session. Access tokens carry the session id, and every request re-validates
/// that the session is not revoked — this gives immediate logout / revocation.
/// The selected company context is stored server-side here; it is never trusted from the client.
/// </summary>
public class UserSession : Entity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid? SelectedCompanyId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
    public string? IpAddress { get; set; }
    public string? DeviceInfo { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
    public void Revoke(DateTimeOffset now, string reason) { RevokedAt ??= now; RevokedReason ??= reason; }
}

public class RefreshToken : Entity
{
    public Guid UserId { get; set; }
    public Guid SessionId { get; set; }
    public UserSession Session { get; set; } = null!;
    public string TokenHash { get; set; } = null!;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedByTokenId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? DeviceInfo { get; set; }
    public string? IpAddress { get; set; }
}
