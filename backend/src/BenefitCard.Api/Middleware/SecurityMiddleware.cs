using System.Security.Cryptography;
using System.Text;
using BenefitCard.Api.Configuration;
using BenefitCard.Contracts;
using BenefitCard.Infrastructure.Authentication;

namespace BenefitCard.Api.Middleware;

/// <summary>Request id, client info for audit, and security headers.</summary>
public sealed class RequestContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http, RequestContext ctx)
    {
        // Accept a well-formed inbound id (from Nginx / the web client) for end-to-end correlation, else keep the generated one.
        var inbound = http.Request.Headers["X-Request-Id"].ToString();
        if (inbound.Length is > 0 and <= 64 && inbound.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) http.TraceIdentifier = inbound;
        ctx.RequestId = http.TraceIdentifier;
        ctx.IpAddress = http.Connection.RemoteIpAddress?.ToString();
        ctx.UserAgent = http.Request.Headers.UserAgent.ToString();
        http.Response.Headers["X-Request-Id"] = http.TraceIdentifier;

        var h = http.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        h["Cross-Origin-Opener-Policy"] = "same-origin";
        if (!http.Request.Path.StartsWithSegments("/swagger"))
            h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        if (http.Request.Path.StartsWithSegments("/api")) h.CacheControl = "no-store";

        using (Serilog.Context.LogContext.PushProperty("RequestId", http.TraceIdentifier))
            await next(http);
    }
}

/// <summary>
/// CSRF double-submit check for unsafe methods when the request carries auth cookies.
/// Requests with an explicit Authorization: Bearer header are not cookie-authenticated and are exempt.
/// request-otp / verify-otp carry no ambient authority (the user is not logged in yet) and are exempt.
/// </summary>
public sealed class CsrfMiddleware(RequestDelegate next)
{
    private static readonly string[] Exempt = ["/api/v1/auth/request-otp", "/api/v1/auth/verify-otp"];

    public async Task InvokeAsync(HttpContext http)
    {
        var method = http.Request.Method;
        var unsafeMethod = !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method));
        var cookieAuth = http.Request.Cookies.ContainsKey(AuthCookies.Access) || http.Request.Cookies.ContainsKey(AuthCookies.Refresh);
        var bearer = http.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

        if (unsafeMethod && cookieAuth && !bearer && http.Request.Path.StartsWithSegments("/api")
            && !Exempt.Any(e => http.Request.Path.Equals(e, StringComparison.OrdinalIgnoreCase)))
        {
            var cookie = http.Request.Cookies[AuthCookies.Csrf] ?? "";
            var header = http.Request.Headers[AuthCookies.CsrfHeader].ToString();
            if (cookie.Length == 0 || cookie.Length != header.Length
                || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(cookie), Encoding.ASCII.GetBytes(header)))
            {
                http.Response.StatusCode = 403;
                await http.Response.WriteAsJsonAsync(new ApiErrorResponse(new("CSRF_FAILED", "درخواست نامعتبر است. صفحه را بازخوانی کنید.", []), http.TraceIdentifier), ApiJson.Options);
                return;
            }
        }
        await next(http);
    }
}
