using BenefitCard.Api.Configuration;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BenefitCard.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth, IOptions<AuthCookieOptions> cookies) : ApiControllerBase
{
    public const string AccessExpiryItem = "access_token_expires";

    private DateTimeOffset AccessExpiry => HttpContext.Items[AccessExpiryItem] as DateTimeOffset? ?? DateTimeOffset.UtcNow;

    /// <summary>Sends a one-time code. Always returns the same generic response (no account enumeration).</summary>
    [HttpPost("request-otp"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<RequestOtpResponse>>> RequestOtp(RequestOtpRequest req, CancellationToken ct) =>
        OkData(await auth.RequestOtpAsync(req, ct));

    /// <summary>Verifies the code, creates a session, and sets HttpOnly auth cookies.</summary>
    [HttpPost("verify-otp"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<CurrentUserDto>>> VerifyOtp(VerifyOtpRequest req, CancellationToken ct)
    {
        var result = await auth.VerifyOtpAsync(req, ct);
        AuthCookies.Issue(Response, cookies.Value, result.Access, result.Refresh);
        return OkData(result.User);
    }

    /// <summary>Selects the company context for this session. The membership is validated server-side.</summary>
    [HttpPost("select-context"), Authorize]
    public async Task<ActionResult<ApiResponse<CurrentUserDto>>> SelectContext(SelectContextRequest req, CancellationToken ct) =>
        OkData(await auth.SelectContextAsync(req, AccessExpiry, ct));

    /// <summary>Rotates the refresh token (reuse of an old token revokes the session).</summary>
    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<RefreshResultDto>>> Refresh(CancellationToken ct)
    {
        try
        {
            var (access, refresh) = await auth.RefreshAsync(Request.Cookies[AuthCookies.Refresh], ct);
            AuthCookies.Issue(Response, cookies.Value, access, refresh);
            return OkData(new RefreshResultDto(access.ExpiresAt));
        }
        catch (Application.Common.UnauthorizedAppException)
        {
            AuthCookies.Clear(Response, cookies.Value);
            throw;
        }
    }

    /// <summary>Revokes the current session and its refresh tokens and clears the auth cookies.</summary>
    [HttpPost("logout"), AllowAnonymous, ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(Request.Cookies[AuthCookies.Refresh], ct);
        AuthCookies.Clear(Response, cookies.Value);
        return NoContent();
    }

    /// <summary>The signed-in user: profile, system roles, effective permissions, current company context and the companies available for context selection.</summary>
    [HttpGet("me"), Authorize]
    public async Task<ActionResult<ApiResponse<CurrentUserDto>>> Me(CancellationToken ct) => OkData(await auth.MeAsync(AccessExpiry, ct));
}
