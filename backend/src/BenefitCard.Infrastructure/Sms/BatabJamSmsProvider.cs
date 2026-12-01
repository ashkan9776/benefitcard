using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BenefitCard.Infrastructure.Sms;

/// <summary>
/// Configuration for the Batab Jam (باتاب جم) SMS panel, reached through the Senik static-IP relay.
/// Bound from <c>Sms:BatabJam</c>. Every value comes from environment variables / user-secrets — never from source control.
/// </summary>
public sealed class BatabJamOptions
{
    public const string Section = "Sms:BatabJam";

    /// <summary>Relay base address, e.g. <c>http://relay-ip:port</c>. The relay's static IP is the one whitelisted at Batab Jam.</summary>
    public string RelayBaseUrl { get; set; } = "";
    /// <summary>Relay login (User/PanelLogin).</summary>
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    /// <summary>Batab Jam web-service token issued for the panel (passed through to the relay as AccessToken).</summary>
    public string PanelToken { get; set; } = "";
    /// <summary>Dedicated sender line (سرشماره).</summary>
    public string SenderNumber { get; set; } = "";
    /// <summary>"Local" sends 09xxxxxxxxx (what the Senik ERP sends through this relay today); "International" sends 98xxxxxxxxxx (format in the Batab Jam API document).</summary>
    public string RecipientFormat { get; set; } = "Local";
    public int TimeoutSeconds { get; set; } = 20;
    /// <summary>How long a relay login token is reused before logging in again. The relay's real token lifetime is not documented.</summary>
    public int LoginCacheMinutes { get; set; } = 20;

    public IReadOnlyList<string> Validate()
    {
        var missing = new List<string>();
        if (!Uri.TryCreate(RelayBaseUrl, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https")) missing.Add("RelayBaseUrl");
        if (string.IsNullOrWhiteSpace(UserName)) missing.Add("UserName");
        if (string.IsNullOrWhiteSpace(Password)) missing.Add("Password");
        if (string.IsNullOrWhiteSpace(PanelToken)) missing.Add("PanelToken");
        if (string.IsNullOrWhiteSpace(SenderNumber)) missing.Add("SenderNumber");
        if (RecipientFormat is not ("Local" or "International")) missing.Add("RecipientFormat (Local|International)");
        return missing;
    }
}

/// <summary>
/// Batab Jam SMS adapter. Protocol (identical to the production Senik ERP integration, panel type 11 "BatabJam With Static ip"):
/// <list type="number">
/// <item><c>POST {relay}/User/PanelLogin</c> <c>{ UserName, Password }</c> → <c>{ userId, accessToken }</c></item>
/// <item><c>POST {relay}/SMS/Send</c> with <c>Authorization: Bearer {accessToken}</c> and
/// <c>{ ServerIpAddress, AccessToken = PanelToken, SenderNumber, MessageBodies[], RecipientNumbers[] }</c>
/// → <c>{ messageId, statusCode, blackListCount, success, messages }</c></item>
/// </list>
/// Status codes follow the Batab Jam "Messages/Send" table (web-service guide v1.5); the relay adds 66 = insufficient credit.
/// The relay exposes no delivery-report endpoint, so delivery status stays at "Sent".
/// Message bodies are never logged (they contain OTP codes).
/// </summary>
public sealed class BatabJamSmsProvider(HttpClient http, IOptions<BatabJamOptions> options, TimeProvider clock, ILogger<BatabJamSmsProvider> logger) : ISmsProvider
{
    public const string HttpClientName = "batabjam";
    /// <summary>Responses: case-insensitive. Requests: PascalCase property names, exactly as the ERP (Newtonsoft) sends them.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions Outbound = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly SemaphoreSlim LoginLock = new(1, 1);
    private static string? _cachedToken;
    private static DateTimeOffset _cachedUntil;

    private readonly BatabJamOptions _o = options.Value;

    public string Name => "batabjam";
    public bool IsMock => false;

    public async Task<SmsSendResult> SendAsync(string mobile, string text, CancellationToken ct = default)
    {
        var recipient = FormatRecipient(mobile);
        try
        {
            var token = await GetLoginTokenAsync(forceRefresh: false, ct);
            var response = await PostSendAsync(token, recipient, text, ct);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                // Relay token expired earlier than our cache assumed: log in once more and retry.
                response.Dispose();
                token = await GetLoginTokenAsync(forceRefresh: true, ct);
                response = await PostSendAsync(token, recipient, text, ct);
            }

            using (response)
            {
                var raw = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogError("Batab Jam relay returned HTTP {Status} for {Mobile}", (int)response.StatusCode, MobileNumber.Mask(mobile));
                    return new SmsSendResult(false, null, $"HTTP {(int)response.StatusCode} از سرور پیامک");
                }

                SendResponse? body;
                try { body = JsonSerializer.Deserialize<SendResponse>(raw, Json); }
                catch (JsonException) { body = null; }
                if (body is null) return new SmsSendResult(false, null, "پاسخ نامعتبر از سرور پیامک");

                if (body.MessageId > 0 && StatusCodes.IsAccepted(body.StatusCode))
                {
                    if (body.BlackListCount > 0) logger.LogWarning("Batab Jam: {Mobile} is on the blacklist", MobileNumber.Mask(mobile));
                    return new SmsSendResult(true, body.MessageId.ToString(), null);
                }

                var reason = StatusCodes.Describe(body.StatusCode);
                logger.LogError("Batab Jam rejected SMS to {Mobile}: status {Code} ({Reason}), messageId {MessageId}",
                    MobileNumber.Mask(mobile), body.StatusCode, reason, body.MessageId);
                return new SmsSendResult(false, null, $"باتاب جم [{body.StatusCode}]: {reason}");
            }
        }
        catch (BatabJamLoginException ex)
        {
            return new SmsSendResult(false, null, ex.Message);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Batab Jam relay unreachable ({Relay})", _o.RelayBaseUrl);
            return new SmsSendResult(false, null, "عدم دسترسی به سرور پیامک");
        }
    }

    /// <summary>No delivery-report endpoint is exposed by the relay; messages remain "Sent".</summary>
    public Task<IReadOnlyList<SmsDeliveryStatus>> GetDeliveryStatusAsync(IReadOnlyList<string> providerMessageIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SmsDeliveryStatus>>([]);

    // ------------------------------------------------------------------ internals

    private Task<HttpResponseMessage> PostSendAsync(string token, string recipient, string text, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "SMS/Send")
        {
            Content = JsonContent.Create(new
            {
                ServerIpAddress = RelayAuthority(),
                AccessToken = _o.PanelToken,
                SenderNumber = _o.SenderNumber,
                MessageBodies = new[] { text },
                RecipientNumbers = new[] { recipient },
            }, options: Outbound),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http.SendAsync(request, ct);
    }

    private async Task<string> GetLoginTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        if (!forceRefresh && _cachedToken is not null && clock.GetUtcNow() < _cachedUntil) return _cachedToken;
        await LoginLock.WaitAsync(ct);
        try
        {
            if (!forceRefresh && _cachedToken is not null && clock.GetUtcNow() < _cachedUntil) return _cachedToken;

            using var response = await http.PostAsJsonAsync("User/PanelLogin", new { UserName = _o.UserName, Password = _o.Password }, Outbound, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);
            LoginResponse? body = null;
            try { body = JsonSerializer.Deserialize<LoginResponse>(raw, Json); } catch (JsonException) { }

            if (!response.IsSuccessStatusCode || string.IsNullOrEmpty(body?.AccessToken))
            {
                _cachedToken = null;
                logger.LogError("Batab Jam relay login failed (HTTP {Status})", (int)response.StatusCode);
                throw new BatabJamLoginException("ورود به سرور پیامک ناموفق بود (نام کاربری یا رمز عبور پنل).");
            }

            _cachedToken = body.AccessToken;
            _cachedUntil = clock.GetUtcNow().AddMinutes(Math.Max(1, _o.LoginCacheMinutes));
            return _cachedToken;
        }
        finally
        {
            LoginLock.Release();
        }
    }

    /// <summary>"host:port" of the relay, sent as ServerIpAddress exactly like the ERP does.</summary>
    private string RelayAuthority()
    {
        var u = new Uri(_o.RelayBaseUrl);
        return u.IsDefaultPort ? u.Host : $"{u.Host}:{u.Port}";
    }

    private string FormatRecipient(string normalizedMobile) =>
        _o.RecipientFormat == "International" && normalizedMobile.StartsWith('0') ? "98" + normalizedMobile[1..] : normalizedMobile;

    /// <summary>Test hook: clears the shared login cache.</summary>
    internal static void ResetLoginCache() { _cachedToken = null; _cachedUntil = default; }

    private sealed record LoginResponse(int UserId, string? AccessToken);

    private sealed record SendResponse(
        [property: JsonPropertyName("messageId")] long MessageId,
        [property: JsonPropertyName("statusCode")] int StatusCode,
        [property: JsonPropertyName("blackListCount")] int BlackListCount);

    private sealed class BatabJamLoginException(string message) : Exception(message);

    /// <summary>Batab Jam Messages/Send status codes (guide v1.5, table 12) + relay code 66.</summary>
    public static class StatusCodes
    {
        public static bool IsAccepted(int code) => code is 0 or 1 or 2;

        private static readonly Dictionary<int, string> Text = new()
        {
            [0] = "موفقیت آمیز", [1] = "ارسال تکی انجام شده است", [2] = "ارسال نظیر به نظیر انجام شده است",
            [4] = "تعداد گیرندگان با تعداد پیامک همخوانی ندارد", [5] = "متن پیامک دارای کلمه (کلمات) فیلتر شده است",
            [6] = "مجاز به ارسال لینک در متن پیامک نمی‌باشید", [7] = "لیست گیرندگان خالی است",
            [8] = "سازمان یافت نشد یا غیرفعال است یا احراز هویت نشده یا ارسال آن غیرفعال است", [9] = "سازمان غیرفعال است",
            [10] = "سازمان منقضی شده است", [11] = "سازمان جاری یا یکی از سازمان‌های پدر غیرفعال است",
            [12] = "زمان ارسال خارج از بازه مجاز سازمان است", [13] = "کاربر غیرفعال است", [14] = "کاربر منقضی شده است",
            [15] = "اطلاعات کاربر پیدا نشد یا احراز هویت انجام نشده یا ارسال کاربر غیرفعال است", [16] = "سازمان والد منقضی شده است",
            [17] = "شماره فرستنده معتبر نیست یا قابلیت ارسال از شما گرفته شده است", [18] = "شماره فرستنده غیرفعال است",
            [19] = "شماره فرستنده منقضی شده است", [20] = "سرویس ارسال در دسترس نمی‌باشد", [21] = "خطا در ثبت در صف ارسال",
            [22] = "لیست گیرندگان با توجه به لیست سیاه خالی است", [23] = "تعداد گیرندگان با توجه به بخش‌های پیامک بیشتر از ۱۰۰ است",
            [24] = "متن پیامک خالی است", [25] = "ناموفق", [26] = "تعداد گیرندگان بیشتر از ۱۰۰ است", [27] = "خطا در ثبت صف",
            [33] = "توکن وارد نشده است", [34] = "توکن یافت نشد یا اشتباه وارد شده یا تأیید نشده است", [35] = "آی‌پی نامعتبر است",
            [36] = "خطا در حذف بلک‌لیست‌ها", [37] = "خطا در چک کردن استثناءها", [38] = "خطا در دریافت اطلاعات توکن",
            [66] = "شارژ پنل کافی نمی‌باشد",
        };

        public static string Describe(int code) => Text.GetValueOrDefault(code, "خطای ناشناخته");
    }
}
