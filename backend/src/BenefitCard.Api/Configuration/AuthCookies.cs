using BenefitCard.Application.Interfaces;

namespace BenefitCard.Api.Configuration;

public sealed class AuthCookieOptions
{
    public const string Section = "AuthCookies";
    /// <summary>Must be true in production (HTTPS). Development over plain http sets false.</summary>
    public bool Secure { get; set; } = true;
    public string? Domain { get; set; }
}

/// <summary>
/// Token transport. Both tokens are HttpOnly (unreadable by JS → not stealable through XSS).
/// The refresh cookie is path-scoped to the auth endpoints. A separate, readable CSRF cookie implements
/// double-submit protection for state-changing requests authenticated by cookie.
/// </summary>
public static class AuthCookies
{
    public const string Access = "bc_at";
    public const string Refresh = "bc_rt";
    public const string Csrf = "bc_csrf";
    public const string CsrfHeader = "X-CSRF-Token";
    public const string RefreshPath = "/api/v1/auth";

    private static CookieOptions Options(AuthCookieOptions o, string path, bool httpOnly, DateTimeOffset? expires) => new()
    {
        HttpOnly = httpOnly, Secure = o.Secure, SameSite = SameSiteMode.Strict, Path = path, Domain = o.Domain, Expires = expires, IsEssential = true,
    };

    public static void Issue(HttpResponse res, AuthCookieOptions o, AccessToken access, IssuedRefreshToken refresh)
    {
        res.Cookies.Append(Access, access.Token, Options(o, "/", true, refresh.ExpiresAt));
        res.Cookies.Append(Refresh, refresh.RawToken, Options(o, RefreshPath, true, refresh.ExpiresAt));
        res.Cookies.Append(Csrf, Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)), Options(o, "/", false, refresh.ExpiresAt));
    }

    public static void Clear(HttpResponse res, AuthCookieOptions o)
    {
        res.Cookies.Delete(Access, Options(o, "/", true, null));
        res.Cookies.Delete(Refresh, Options(o, RefreshPath, true, null));
        res.Cookies.Delete(Csrf, Options(o, "/", false, null));
    }
}
