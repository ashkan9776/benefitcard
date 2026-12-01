using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Application.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BenefitCard.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "benefitcard";
    public string Audience { get; set; } = "benefitcard-web";
    /// <summary>HMAC-SHA256 signing key, at least 32 bytes. Supplied via environment (Jwt__SigningKey). Never committed.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 10;
    public int RefreshTokenDays { get; set; } = 14;
    public int SessionDays { get; set; } = 30;

    public SymmetricSecurityKey Key() => new(Encoding.UTF8.GetBytes(SigningKey));

    public void Validate()
    {
        if (Encoding.UTF8.GetByteCount(SigningKey) < 32) throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes (set Jwt__SigningKey).");
    }
}

public sealed class SecurityOptions
{
    public const string Section = "Security";
    /// <summary>Key for HMAC of OTPs / refresh tokens / PANs. At least 32 bytes, from environment (Security__HashingKey).</summary>
    public string HashingKey { get; set; } = "";
}

public static class AppClaims
{
    public const string Subject = JwtRegisteredClaimNames.Sub;
    public const string Session = "sid";
}

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock) : ITokenService
{
    private readonly JwtOptions _o = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public TimeSpan SessionLifetime => TimeSpan.FromDays(_o.SessionDays);

    public AccessToken CreateAccessToken(Guid userId, Guid sessionId)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(_o.AccessTokenMinutes);
        // Deliberately minimal: roles, permissions and company context are resolved server-side per request.
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity([
                new Claim(AppClaims.Subject, userId.ToString()),
                new Claim(AppClaims.Session, sessionId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            ]),
            SigningCredentials = new SigningCredentials(_o.Key(), SecurityAlgorithms.HmacSha256),
        });
        return new AccessToken(token, expires);
    }

    public IssuedRefreshToken CreateRefreshToken()
    {
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(48));
        return new IssuedRefreshToken(raw, HashRefreshToken(raw), clock.GetUtcNow().AddDays(_o.RefreshTokenDays));
    }

    public string HashRefreshToken(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}

public sealed class HmacSecretHasher : ISecretHasher
{
    private readonly byte[] _key;

    public HmacSecretHasher(IOptions<SecurityOptions> options)
    {
        _key = Encoding.UTF8.GetBytes(options.Value.HashingKey);
        if (_key.Length < 32) throw new InvalidOperationException("Security:HashingKey must be at least 32 bytes (set Security__HashingKey).");
    }

    public string Hash(string value) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)));

    public bool Verify(string value, string hash)
    {
        var computed = Encoding.ASCII.GetBytes(Hash(value));
        var expected = Encoding.ASCII.GetBytes(hash);
        return CryptographicOperations.FixedTimeEquals(computed, expected);
    }
}

/// <summary>Scoped holder populated once per request after token validation (see API authentication setup).</summary>
public sealed class RequestContext : IRequestContext
{
    private static readonly IReadOnlySet<string> Empty = new HashSet<string>();

    public bool IsAuthenticated => UserId is not null;
    public Guid? UserId { get; private set; }
    public Guid? SessionId { get; private set; }
    public Guid? CompanyId { get; private set; }
    public Guid? MembershipId { get; private set; }
    public string? CompanyRoleCode { get; private set; }
    public bool IsSystemAdmin { get; private set; }
    public IReadOnlySet<string> Permissions { get; private set; } = Empty;
    public IReadOnlyList<string> SystemRoles { get; private set; } = [];
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? RequestId { get; set; }

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public void SetPrincipal(ResolvedPrincipal p)
    {
        UserId = p.UserId;
        SessionId = p.SessionId;
        CompanyId = p.CompanyId;
        MembershipId = p.MembershipId;
        CompanyRoleCode = p.CompanyRoleCode;
        IsSystemAdmin = p.IsSystemAdmin;
        Permissions = p.Permissions;
        SystemRoles = p.SystemRoles;
    }
}

public sealed class DataScope : IDataScope
{
    public DataScopeMode Mode { get; private set; } = DataScopeMode.None;
    public Guid? CompanyId { get; private set; }
    public Guid? UserId { get; private set; }

    public void UseSystem() { Mode = DataScopeMode.System; CompanyId = null; UserId = null; }
    public void UseCompany(Guid companyId) { Mode = DataScopeMode.Company; CompanyId = companyId; UserId = null; }
    public void UsePersonal(Guid userId) { Mode = DataScopeMode.Personal; UserId = userId; CompanyId = null; }
}
