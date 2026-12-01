using System.Security.Cryptography;
using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts.Auth;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BenefitCard.Application.Features.Authentication;

public sealed record AuthResult(CurrentUserDto User, AccessToken Access, IssuedRefreshToken Refresh);

public sealed class AuthService(
    IAppDbContext db,
    ITokenService tokens,
    ISecretHasher hasher,
    SmsService sms,
    PrincipalResolver principals,
    IAuditLogger audit,
    IRequestContext ctx,
    IOptions<OtpOptions> otpOptions,
    TimeProvider clock,
    ILogger<AuthService> logger)
{
    private readonly OtpOptions _otp = otpOptions.Value;
    /// <summary>Window in which a just-rotated refresh token is accepted again (parallel tabs) without being treated as theft.</summary>
    private static readonly TimeSpan RefreshReuseGrace = TimeSpan.FromSeconds(20);

    public const string GenericOtpMessage = "اگر این شماره در سامانه ثبت شده باشد، کد تأیید برای آن ارسال می‌شود.";

    // ------------------------------------------------------------------ request-otp

    public async Task<RequestOtpResponse> RequestOtpAsync(RequestOtpRequest req, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(req.Mobile, out var mobile))
            throw new AppValidationException("mobile", "شماره موبایل معتبر نیست.");

        var now = clock.GetUtcNow();
        var ip = ctx.IpAddress;
        var hourAgo = now.AddHours(-1);

        var last = await db.OtpRequests.Where(o => o.Mobile == mobile).OrderByDescending(o => o.CreatedAt)
            .Select(o => (DateTimeOffset?)o.CreatedAt).FirstOrDefaultAsync(ct);
        if (last is { } l && now - l < TimeSpan.FromSeconds(_otp.ResendCooldownSeconds))
            throw new RateLimitedException((int)Math.Ceiling(_otp.ResendCooldownSeconds - (now - l).TotalSeconds),
                "برای دریافت کد جدید کمی صبر کنید.");

        var perMobile = await db.OtpRequests.CountAsync(o => o.Mobile == mobile && o.CreatedAt > hourAgo, ct);
        var perIp = ip is null ? 0 : await db.OtpRequests.CountAsync(o => o.IpAddress == ip && o.CreatedAt > hourAgo, ct);
        if (perMobile >= _otp.MaxPerMobilePerHour || perIp >= _otp.MaxPerIpPerHour)
        {
            await audit.WriteNowAsync("auth.otp.throttled", "Mobile", MobileNumber.Mask(mobile), result: AuditResult.Denied,
                details: perMobile >= _otp.MaxPerMobilePerHour ? "per-mobile limit" : "per-ip limit", ct: ct);
            throw new RateLimitedException(3600);
        }

        // Supersede any outstanding codes for this number.
        await db.OtpRequests.Where(o => o.Mobile == mobile && o.ConsumedAt == null && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.InvalidatedAt, now), ct);

        var user = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Mobile == mobile).Select(u => new { u.Id, u.IsActive }).FirstOrDefaultAsync(ct);
        var eligible = user is { IsActive: true };

        var code = GenerateCode(_otp.CodeLength);
        var otp = new OtpRequest
        {
            Mobile = mobile,
            Purpose = OtpPurpose.Login,
            ExpiresAt = now.AddSeconds(_otp.ExpirySeconds),
            CreatedAt = now,
            IpAddress = ip,
            Delivered = eligible,
        };
        otp.CodeHash = hasher.Hash(OtpHashInput(otp.Id, code));
        db.OtpRequests.Add(otp);
        await db.SaveChangesAsync(ct);

        // Unknown and inactive numbers get the same response and the same throttling, but no SMS (no enumeration, no SMS cost).
        if (eligible) await sms.SendOtpAsync(mobile, code, user!.Id, ct);

        await audit.WriteNowAsync("auth.otp.requested", "Mobile", MobileNumber.Mask(mobile), result: AuditResult.Success,
            details: eligible ? "sent" : "not-sent:no-active-user", actorUserIdOverride: user?.Id, ct: ct);

        return new RequestOtpResponse(GenericOtpMessage, _otp.ExpirySeconds, _otp.ResendCooldownSeconds);
    }

    // ------------------------------------------------------------------ verify-otp

    public async Task<AuthResult> VerifyOtpAsync(VerifyOtpRequest req, CancellationToken ct)
    {
        if (!MobileNumber.TryNormalize(req.Mobile, out var mobile)) throw new AuthFailedException();
        var code = MobileNumber.ToAsciiDigits(req.Code?.Trim() ?? "");
        var now = clock.GetUtcNow();
        var masked = MobileNumber.Mask(mobile);

        var failedRecently = await db.OtpRequests.Where(o => o.Mobile == mobile && o.CreatedAt > now.AddHours(-1)).SumAsync(o => o.AttemptCount, ct);
        if (failedRecently >= _otp.MaxFailedVerificationsPerHour)
        {
            await audit.WriteNowAsync("auth.login.blocked", "Mobile", masked, result: AuditResult.Denied, details: "too many attempts", ct: ct);
            throw new RateLimitedException(3600, "تعداد تلاش‌های ناموفق بیش از حد مجاز است. یک ساعت دیگر تلاش کنید.");
        }

        var otp = await db.OtpRequests
            .Where(o => o.Mobile == mobile && o.Purpose == OtpPurpose.Login && o.ConsumedAt == null && o.InvalidatedAt == null)
            .OrderByDescending(o => o.CreatedAt).FirstOrDefaultAsync(ct);

        if (otp is null || otp.ExpiresAt <= now)
        {
            await audit.WriteNowAsync("auth.login.failed", "Mobile", masked, result: AuditResult.Failure, details: otp is null ? "no-active-otp" : "expired", ct: ct);
            throw new AuthFailedException();
        }

        if (otp.AttemptCount >= _otp.MaxAttempts)
        {
            otp.InvalidatedAt = now;
            await db.SaveChangesAsync(ct);
            await audit.WriteNowAsync("auth.login.failed", "Mobile", masked, result: AuditResult.Denied, details: "attempts-exceeded", ct: ct);
            throw new AuthFailedException("OTP_ATTEMPTS_EXCEEDED", "تعداد تلاش‌ها بیش از حد مجاز است. کد جدید دریافت کنید.");
        }

        otp.AttemptCount++;
        var matches = code.Length == _otp.CodeLength && hasher.Verify(OtpHashInput(otp.Id, code), otp.CodeHash);
        if (!matches || !otp.Delivered)
        {
            if (otp.AttemptCount >= _otp.MaxAttempts) otp.InvalidatedAt = now;
            await db.SaveChangesAsync(ct);
            await audit.WriteNowAsync("auth.login.failed", "Mobile", masked, result: AuditResult.Failure, details: "wrong-code", ct: ct);
            if (otp.InvalidatedAt is not null)
                throw new AuthFailedException("OTP_ATTEMPTS_EXCEEDED", "تعداد تلاش‌ها بیش از حد مجاز است. کد جدید دریافت کنید.");
            throw new AuthFailedException();
        }
        await db.SaveChangesAsync(ct);

        // Atomic consume: concurrent verifications with the same code cannot both succeed (replay protection).
        var consumed = await db.OtpRequests
            .Where(o => o.Id == otp.Id && o.ConsumedAt == null && o.InvalidatedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ConsumedAt, now), ct);
        if (consumed != 1)
        {
            await audit.WriteNowAsync("auth.login.failed", "Mobile", masked, result: AuditResult.Denied, details: "replay", ct: ct);
            throw new AuthFailedException();
        }

        var user = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Mobile == mobile, ct);
        if (user is null || !user.IsActive)
        {
            await audit.WriteNowAsync("auth.login.failed", "User", user?.Id, result: AuditResult.Denied, details: "user-inactive", ct: ct);
            throw new AuthFailedException();
        }

        var available = await principals.AvailableCompaniesAsync(user.Id, ct);
        var isAdmin = await db.UserSystemRoles.IgnoreQueryFilters().AnyAsync(r => r.UserId == user.Id, ct);

        var session = new UserSession
        {
            UserId = user.Id,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.Add(tokens.SessionLifetime),
            IpAddress = ctx.IpAddress,
            DeviceInfo = Truncate(ctx.UserAgent, 300),
            // Auto-select when there is exactly one company and no system role: saves a step, still validated per request.
            SelectedCompanyId = !isAdmin && available.Count == 1 ? available[0].CompanyId : null,
        };
        db.UserSessions.Add(session);
        var refresh = tokens.CreateRefreshToken();
        db.RefreshTokens.Add(NewRefreshRow(session, refresh, now));
        user.RecordLogin(now);
        await db.SaveChangesAsync(ct);

        await audit.WriteNowAsync("auth.login.succeeded", "User", user.Id, result: AuditResult.Success, actorUserIdOverride: user.Id, ct: ct);
        logger.LogInformation("User {UserId} signed in (session {SessionId})", user.Id, session.Id);

        var access = tokens.CreateAccessToken(user.Id, session.Id);
        return new AuthResult(await BuildCurrentUserAsync(user.Id, session.Id, access.ExpiresAt, ct), access, refresh);
    }

    // ------------------------------------------------------------------ select-context

    public async Task<CurrentUserDto> SelectContextAsync(SelectContextRequest req, DateTimeOffset accessExpiresAt, CancellationToken ct)
    {
        var userId = ctx.RequireUserId();
        var sessionId = ctx.SessionId ?? throw new UnauthorizedAppException();
        var session = await db.UserSessions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct)
                      ?? throw new UnauthorizedAppException();

        if (req.CompanyId is { } companyId)
        {
            var available = await principals.AvailableCompaniesAsync(userId, ct);
            if (available.All(a => a.CompanyId != companyId))
            {
                await audit.WriteNowAsync("auth.context.denied", "Company", companyId, companyId, result: AuditResult.Denied, ct: ct);
                throw new ForbiddenException("شما در این شرکت عضویت فعال ندارید.");
            }
        }

        var old = session.SelectedCompanyId;
        session.SelectedCompanyId = req.CompanyId;
        audit.Add("auth.context.selected", "UserSession", sessionId, req.CompanyId, new { companyId = old }, new { companyId = req.CompanyId });
        await db.SaveChangesAsync(ct);
        return await BuildCurrentUserAsync(userId, sessionId, accessExpiresAt, ct);
    }

    // ------------------------------------------------------------------ refresh / logout

    public async Task<(AccessToken Access, IssuedRefreshToken Refresh)> RefreshAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) throw new UnauthorizedAppException("REFRESH_INVALID");
        var hash = tokens.HashRefreshToken(rawRefreshToken);
        var now = clock.GetUtcNow();

        var token = await db.RefreshTokens.IgnoreQueryFilters().Include(t => t.Session).ThenInclude(s => s.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null) throw new UnauthorizedAppException("REFRESH_INVALID");

        var session = token.Session;
        if (token.RevokedAt is { } revokedAt)
        {
            var benign = token.ReplacedByTokenId is not null && now - revokedAt < RefreshReuseGrace && session.IsActive(now);
            if (!benign)
            {
                // A rotated token came back outside the grace window: treat as stolen and kill the whole session.
                session.Revoke(now, "refresh-token-reuse");
                await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.SessionId == session.Id && t.RevokedAt == null)
                    .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, now), ct);
                await db.SaveChangesAsync(ct);
                await audit.WriteNowAsync("auth.refresh.reuse-detected", "UserSession", session.Id, result: AuditResult.Denied,
                    actorUserIdOverride: session.UserId, ct: ct);
                throw new UnauthorizedAppException("REFRESH_INVALID");
            }
        }
        else if (token.ExpiresAt <= now)
            throw new UnauthorizedAppException("REFRESH_EXPIRED");

        if (!session.IsActive(now) || !session.User.IsActive)
            throw new UnauthorizedAppException("SESSION_REVOKED");

        var next = tokens.CreateRefreshToken();
        var row = NewRefreshRow(session, next, now);
        db.RefreshTokens.Add(row);
        if (token.RevokedAt is null)
        {
            token.RevokedAt = now;
            token.ReplacedByTokenId = row.Id;
        }
        session.LastSeenAt = now;
        await db.SaveChangesAsync(ct);

        return (tokens.CreateAccessToken(session.UserId, session.Id), next);
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        Guid? sessionId = ctx.SessionId;
        if (sessionId is null && !string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var hash = tokens.HashRefreshToken(rawRefreshToken);
            sessionId = await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.TokenHash == hash).Select(t => (Guid?)t.SessionId).FirstOrDefaultAsync(ct);
        }
        if (sessionId is null) return;

        await db.UserSessions.IgnoreQueryFilters().Where(s => s.Id == sessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAt, now).SetProperty(s => s.RevokedReason, "logout"), ct);
        await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.SessionId == sessionId && t.RevokedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, now), ct);
        await audit.WriteNowAsync("auth.logout", "UserSession", sessionId, ct: ct);
    }

    /// <summary>Revokes every session of a user (deactivation, security events).</summary>
    public async Task RevokeAllSessionsAsync(Guid userId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.UserSessions.IgnoreQueryFilters().Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAt, now).SetProperty(s => s.RevokedReason, reason), ct);
        await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, now), ct);
    }

    // ------------------------------------------------------------------ me

    public Task<CurrentUserDto> MeAsync(DateTimeOffset accessExpiresAt, CancellationToken ct) =>
        BuildCurrentUserAsync(ctx.RequireUserId(), ctx.SessionId ?? throw new UnauthorizedAppException(), accessExpiresAt, ct);

    private async Task<CurrentUserDto> BuildCurrentUserAsync(Guid userId, Guid sessionId, DateTimeOffset accessExpiresAt, CancellationToken ct)
    {
        var principal = await principals.ResolveAsync(userId, sessionId, ct) ?? throw new UnauthorizedAppException();
        var user = await db.Users.IgnoreQueryFilters().AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var available = await principals.AvailableCompaniesAsync(userId, ct);
        var current = principal.CompanyId is { } cid ? available.FirstOrDefault(a => a.CompanyId == cid) : null;

        return new CurrentUserDto(
            user.Id, user.Mobile, user.FullName, user.NationalCode, user.Email,
            principal.IsSystemAdmin, principal.SystemRoles, principal.Permissions.Order().ToList(),
            current, available,
            RequiresContextSelection: current is null && !principal.IsSystemAdmin && available.Count > 1,
            accessExpiresAt);
    }

    // ------------------------------------------------------------------ helpers

    private RefreshToken NewRefreshRow(UserSession session, IssuedRefreshToken issued, DateTimeOffset now) => new()
    {
        UserId = session.UserId,
        SessionId = session.Id,
        TokenHash = issued.Hash,
        ExpiresAt = issued.ExpiresAt < session.ExpiresAt ? issued.ExpiresAt : session.ExpiresAt,
        CreatedAt = now,
        DeviceInfo = Truncate(ctx.UserAgent, 300),
        IpAddress = ctx.IpAddress,
    };

    internal static string GenerateCode(int length)
    {
        var max = (int)Math.Pow(10, length);
        return RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', length));
    }

    private static string OtpHashInput(Guid otpId, string code) => $"otp:{otpId:N}:{code}";

    private static string? Truncate(string? s, int n) => s is null || s.Length <= n ? s : s[..n];
}
