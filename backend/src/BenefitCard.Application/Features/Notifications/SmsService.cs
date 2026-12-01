using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Settings;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Sms;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Application.Features.Notifications;

public static class TemplateCodes
{
    public const string CardAssigned = "CARD_ASSIGNED";
    public const string CardActivated = "CARD_ACTIVATED";
    public const string CardInfo = "CARD_INFO";
    public const string CardExpiryReminder = "CARD_EXPIRY_REMINDER";
}

public sealed class SmsService(
    IAppDbContext db, ISmsProvider provider, IAuditLogger audit, IRequestContext ctx, SettingsService settings,
    IBackgroundJobScheduler jobs, TimeProvider clock, ILogger<SmsService> logger)
{
    public const int MaxAttempts = 3;
    public const int MaxBulkRecipients = 20_000;

    // ---------- OTP (synchronous, never persisted in clear) ----------

    public async Task SendOtpAsync(string mobile, string code, Guid? userId, CancellationToken ct)
    {
        var signature = await settings.GetAsync(SettingsService.Keys.SmsSignature, ct);
        var text = $"کد ورود شما: {code}\nاین کد را در اختیار دیگران قرار ندهید.\n{signature}";
        var msg = new SmsMessage
        {
            Mobile = mobile,
            Body = text.Replace(code, new string('*', code.Length)),
            Category = SmsCategory.Otp,
            UserId = userId,
            CreatedAt = clock.GetUtcNow(),
        };
        db.SmsMessages.Add(msg);
        await DeliverAsync(msg, text, ct);
        await db.SaveChangesAsync(ct);
    }

    // ---------- Admin single / bulk ----------

    public async Task<SmsMessageDto> SendSingleAsync(SendSmsRequest req, CancellationToken ct)
    {
        string mobile;
        User? user = null;
        if (req.UserId is { } uid)
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct) ?? throw new NotFoundException("user", uid);
            mobile = user.Mobile;
        }
        else mobile = MobileNumber.Normalize(req.Mobile!);

        var (body, templateCode, category) = await ResolveBodyAsync(req.TemplateCode, req.Body, ct);
        var text = await RenderAsync(body, user?.FullName, null, null, ct);
        var msg = new SmsMessage
        {
            Mobile = mobile, Body = text, Category = category, TemplateCode = templateCode,
            UserId = user?.Id, CreatedByUserId = ctx.UserId, CreatedAt = clock.GetUtcNow(),
        };
        db.SmsMessages.Add(msg);
        audit.Add("sms.sent", "SmsMessage", msg.Id, null, null, new { mobile = MobileNumber.Mask(mobile), templateCode });
        await db.SaveChangesAsync(ct);

        await DeliverAsync(msg, text, ct);
        await db.SaveChangesAsync(ct);
        return ToDto(msg, user?.FullName);
    }

    public async Task<BulkSmsResult> SendBulkAsync(BulkSmsRequest req, CancellationToken ct)
    {
        var (body, templateCode, category) = await ResolveBodyAsync(req.TemplateCode, req.Body, ct);
        List<(Guid? UserId, string Mobile, string? Name, Guid? CompanyId, string? CompanyName)> recipients;
        var skipped = 0;

        switch (req.RecipientType)
        {
            case "users":
                var ids = (req.UserIds ?? []).Distinct().ToList();
                recipients = (await db.Users.Where(u => ids.Contains(u.Id) && u.IsActive)
                        .Select(u => new { u.Id, u.Mobile, u.FullName }).ToListAsync(ct))
                    .Select(u => ((Guid?)u.Id, u.Mobile, (string?)u.FullName, (Guid?)null, (string?)null)).ToList();
                skipped = ids.Count - recipients.Count;
                break;
            case "company":
                var companyId = req.CompanyId ?? throw new AppValidationException("companyId", "شرکت انتخاب نشده است.");
                var company = await db.Companies.Where(c => c.Id == companyId).Select(c => new { c.Id, c.Name }).FirstOrDefaultAsync(ct)
                              ?? throw new NotFoundException("company", companyId);
                recipients = (await db.CompanyMemberships.Where(m => m.CompanyId == companyId && m.IsActive && m.User.IsActive)
                        .Select(m => new { m.UserId, m.User.Mobile, m.User.FullName }).ToListAsync(ct))
                    .DistinctBy(m => m.UserId)
                    .Select(m => ((Guid?)m.UserId, m.Mobile, (string?)m.FullName, (Guid?)company.Id, (string?)company.Name)).ToList();
                break;
            case "mobiles":
                var normalized = new List<string>();
                foreach (var raw in req.Mobiles ?? [])
                    if (MobileNumber.TryNormalize(raw, out var n)) normalized.Add(n); else skipped++;
                recipients = normalized.Distinct().Select(m => ((Guid?)null, m, (string?)null, (Guid?)null, (string?)null)).ToList();
                break;
            default:
                throw new AppValidationException("recipientType", "نوع گیرنده نامعتبر است.");
        }

        if (recipients.Count == 0) throw new AppValidationException("recipients", "هیچ گیرنده معتبری یافت نشد.");
        if (recipients.Count > MaxBulkRecipients) throw new AppValidationException("recipients", $"حداکثر {MaxBulkRecipients} گیرنده مجاز است.");

        var batchId = Guid.CreateVersion7();
        var now = clock.GetUtcNow();
        foreach (var r in recipients)
        {
            db.SmsMessages.Add(new SmsMessage
            {
                Mobile = r.Mobile,
                Body = await RenderAsync(body, r.Name, r.CompanyName, null, ct),
                Category = category == SmsCategory.Manual ? SmsCategory.Bulk : category,
                TemplateCode = templateCode, BatchId = batchId, UserId = r.UserId, CompanyId = r.CompanyId,
                CreatedByUserId = ctx.UserId, CreatedAt = now,
            });
        }
        audit.Add("sms.bulk.queued", "SmsBatch", batchId, req.CompanyId, null,
            new { req.RecipientType, recipients = recipients.Count, skipped, templateCode });
        await db.SaveChangesAsync(ct);

        jobs.Enqueue<SmsDispatchJob>(j => j.DispatchBatchAsync(batchId, CancellationToken.None));
        return new BulkSmsResult(batchId, recipients.Count, skipped);
    }

    public async Task<SmsPreviewDto> PreviewAsync(SmsPreviewRequest req, CancellationToken ct)
    {
        var (body, _, _) = await ResolveBodyAsync(req.TemplateCode, req.Body, ct);
        string? name = null;
        if (req.UserId is { } uid) name = await db.Users.Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        var text = await RenderAsync(body, name ?? "نام کاربر", "نام شرکت", null, ct);
        return new SmsPreviewDto(text, text.Length, Segments(text));
    }

    // ---------- Card notifications (queued, sent by background job) ----------

    /// <summary>Adds templated messages to the current unit of work; call <see cref="EnqueueDispatch"/> after SaveChanges.</summary>
    public async Task<IReadOnlyList<Guid>> QueueForCardsAsync(IReadOnlyList<Card> cards, string templateCode, SmsCategory category, CancellationToken ct)
    {
        var template = await db.NotificationTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == templateCode && t.IsActive, ct);
        if (template is null) { logger.LogWarning("SMS template {Code} missing or inactive; skipping", templateCode); return []; }

        var userIds = cards.Where(c => c.AssignedUserId != null).Select(c => c.AssignedUserId!.Value).Distinct().ToList();
        var companyIds = cards.Where(c => c.CompanyId != null).Select(c => c.CompanyId!.Value).Distinct().ToList();
        var users = await db.Users.Where(u => userIds.Contains(u.Id) && u.IsActive).ToDictionaryAsync(u => u.Id, ct);
        var companies = await db.Companies.Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        var ids = new List<Guid>();
        var now = clock.GetUtcNow();
        foreach (var card in cards)
        {
            if (card.AssignedUserId is not { } uid || !users.TryGetValue(uid, out var user)) continue;
            var companyName = card.CompanyId is { } cid ? companies.GetValueOrDefault(cid) : null;
            var msg = new SmsMessage
            {
                Mobile = user.Mobile,
                Body = await RenderAsync(template.Body, user.FullName, companyName, card, ct),
                Category = category, TemplateCode = templateCode, UserId = uid, CompanyId = card.CompanyId,
                CardId = card.Id, CreatedByUserId = ctx.UserId, CreatedAt = now,
            };
            db.SmsMessages.Add(msg);
            ids.Add(msg.Id);
        }
        return ids;
    }

    public void EnqueueDispatch(IReadOnlyList<Guid> messageIds)
    {
        if (messageIds.Count == 0) return;
        var arr = messageIds.ToArray();
        jobs.Enqueue<SmsDispatchJob>(j => j.DispatchMessagesAsync(arr, CancellationToken.None));
    }

    // ---------- Delivery ----------

    /// <summary>Sends one persisted message through the provider and records the outcome (no SaveChanges).</summary>
    public async Task DeliverAsync(SmsMessage msg, string text, CancellationToken ct)
    {
        msg.Attempts++;
        msg.Provider = provider.Name;
        try
        {
            var result = await provider.SendAsync(msg.Mobile, text, ct);
            if (result.Accepted)
            {
                msg.Status = SmsStatus.Sent;
                msg.ProviderMessageId = result.ProviderMessageId;
                msg.SentAt = clock.GetUtcNow();
                msg.LastError = null;
            }
            else
            {
                msg.LastError = Truncate(result.Error, 500);
                msg.Status = msg.Attempts >= MaxAttempts ? SmsStatus.Failed : SmsStatus.Queued;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "SMS provider {Provider} failed for message {MessageId}", provider.Name, msg.Id);
            msg.LastError = Truncate(ex.Message, 500);
            msg.Status = msg.Attempts >= MaxAttempts ? SmsStatus.Failed : SmsStatus.Queued;
        }
    }

    public async Task<int> RefreshDeliveryStatusAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-3);
        var pending = await db.SmsMessages
            .Where(m => m.Status == SmsStatus.Sent && m.ProviderMessageId != null && m.Provider == provider.Name && m.SentAt > since)
            .OrderBy(m => m.SentAt).Take(500).ToListAsync(ct);
        if (pending.Count == 0) return 0;

        var statuses = await provider.GetDeliveryStatusAsync(pending.Select(p => p.ProviderMessageId!).ToList(), ct);
        var map = statuses.ToDictionary(s => s.ProviderMessageId);
        var changed = 0;
        foreach (var m in pending)
        {
            if (!map.TryGetValue(m.ProviderMessageId!, out var s) || s.Status == m.Status) continue;
            m.Status = s.Status;
            m.DeliveredAt = s.DeliveredAt;
            changed++;
        }
        await db.SaveChangesAsync(ct);
        return changed;
    }

    // ---------- Queries & templates ----------

    public async Task<PagedResult<SmsMessageDto>> ListAsync(SmsListQuery q, CancellationToken ct)
    {
        var query = db.SmsMessages.AsNoTracking().AsQueryable();
        if (q.Status is { } st) query = query.Where(m => m.Status == st);
        if (q.Category is { } cat) query = query.Where(m => m.Category == cat);
        if (q.BatchId is { } b) query = query.Where(m => m.BatchId == b);
        if (q.CompanyId is { } c) query = query.Where(m => m.CompanyId == c);
        if (q.From is { } f) { var from = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); query = query.Where(m => m.CreatedAt >= from); }
        if (q.To is { } t) { var to = new DateTimeOffset(t.AddDays(1).ToDateTime(TimeOnly.MinValue), Jalali.IranOffset); query = query.Where(m => m.CreatedAt < to); }
        if (Paging.CleanSearch(q.Search) is { } s) query = query.Where(m => m.Mobile.Contains(s) || m.Body.Contains(s));

        var page = await query.OrderByDescending(m => m.CreatedAt)
            .Select(m => new { m, UserName = db.Users.IgnoreQueryFilters().Where(u => u.Id == m.UserId).Select(u => u.FullName).FirstOrDefault() })
            .ToPagedAsync(q, ct);
        return new PagedResult<SmsMessageDto>(page.Items.Select(x => ToDto(x.m, x.UserName)).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<IReadOnlyList<SmsTemplateDto>> TemplatesAsync(CancellationToken ct) =>
        await db.NotificationTemplates.AsNoTracking().OrderBy(t => t.Code)
            .Select(t => new SmsTemplateDto(t.Id, t.Code, t.Name, t.Body, t.Category, t.IsActive, t.IsSystem)).ToListAsync(ct);

    public async Task<SmsTemplateDto> UpsertTemplateAsync(Guid? id, UpsertSmsTemplateRequest req, CancellationToken ct)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        NotificationTemplate t;
        if (id is { } tid)
        {
            t = await db.NotificationTemplates.FirstOrDefaultAsync(x => x.Id == tid, ct) ?? throw new NotFoundException("template", tid);
            if (t.IsSystem && t.Code != code) throw new ConflictException("SYSTEM_TEMPLATE", "کد قالب‌های سیستمی قابل تغییر نیست.");
        }
        else
        {
            if (await db.NotificationTemplates.AnyAsync(x => x.Code == code, ct)) throw new ConflictException("DUPLICATE_CODE", "قالبی با این کد وجود دارد.");
            t = new NotificationTemplate { CreatedAt = clock.GetUtcNow() };
            db.NotificationTemplates.Add(t);
        }
        var old = id is null ? null : new { t.Name, t.Body, t.IsActive };
        t.Code = code; t.Name = req.Name.Trim(); t.Body = req.Body.Trim(); t.Category = req.Category; t.IsActive = req.IsActive;
        audit.Add(id is null ? "sms.template.created" : "sms.template.updated", "NotificationTemplate", t.Id, null, old, new { t.Code, t.Name, t.Body, t.IsActive });
        await db.SaveChangesAsync(ct);
        return new SmsTemplateDto(t.Id, t.Code, t.Name, t.Body, t.Category, t.IsActive, t.IsSystem);
    }

    // ---------- helpers ----------

    private async Task<(string Body, string? TemplateCode, SmsCategory Category)> ResolveBodyAsync(string? templateCode, string? body, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(templateCode))
        {
            var t = await db.NotificationTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Code == templateCode && x.IsActive, ct)
                    ?? throw new AppValidationException("templateCode", "قالب پیامک یافت نشد یا غیرفعال است.");
            return (t.Body, t.Code, t.Category);
        }
        if (string.IsNullOrWhiteSpace(body)) throw new AppValidationException("body", "متن پیامک خالی است.");
        return (body.Trim(), null, SmsCategory.Manual);
    }

    private async Task<string> RenderAsync(string body, string? name, string? company, Card? card, CancellationToken ct)
    {
        var signature = await settings.GetAsync(SettingsService.Keys.SmsSignature, ct);
        return body
            .Replace("{name}", name ?? "")
            .Replace("{company}", company ?? "")
            .Replace("{card}", card is null ? "" : CardSerial.Mask(card.SerialNumber))
            .Replace("{expiry}", card is null ? "" : Jalali.FormatDate(card.ExpirationDate))
            .Replace("{status}", card is null ? "" : StatusLabel(card.Status))
            .Replace("{signature}", signature)
            .Trim();
    }

    public static string StatusLabel(CardStatus s) => s switch
    {
        CardStatus.Created => "صادرشده",
        CardStatus.Active => "فعال",
        CardStatus.Suspended => "مسدود موقت",
        CardStatus.Expired => "منقضی",
        CardStatus.Cancelled => "باطل‌شده",
        _ => s.ToString(),
    };

    /// <summary>UCS-2 (Persian) messages: 70 chars single / 67 per part; GSM-7: 160 / 153.</summary>
    public static int Segments(string text)
    {
        var unicode = text.Any(c => c > 127);
        var (single, multi) = unicode ? (70, 67) : (160, 153);
        return text.Length <= single ? 1 : (int)Math.Ceiling(text.Length / (double)multi);
    }

    private static string? Truncate(string? s, int n) => s is null || s.Length <= n ? s : s[..n];

    private static SmsMessageDto ToDto(SmsMessage m, string? userName) => new(
        m.Id, m.Mobile, m.Body, m.Category, m.TemplateCode, m.Status, m.Provider, m.Attempts, m.LastError,
        m.BatchId, m.UserId, userName, m.CompanyId, m.CreatedAt, m.SentAt, m.DeliveredAt);
}

/// <summary>Background dispatch of queued messages. Idempotent: only Queued messages are sent.</summary>
public sealed class SmsDispatchJob(IAppDbContext db, IDataScope scope, SmsService sms, ILogger<SmsDispatchJob> logger)
{
    public Task DispatchBatchAsync(Guid batchId, CancellationToken ct) => DispatchAsync(q => q.Where(m => m.BatchId == batchId), ct);

    public Task DispatchMessagesAsync(Guid[] ids, CancellationToken ct) => DispatchAsync(q => q.Where(m => ids.Contains(m.Id)), ct);

    /// <summary>Recurring sweep: retries messages still queued (transient failures).</summary>
    public Task RetryQueuedAsync(CancellationToken ct) => DispatchAsync(q => q.Where(m => m.Category != SmsCategory.Otp), ct);

    private async Task DispatchAsync(Func<IQueryable<SmsMessage>, IQueryable<SmsMessage>> filter, CancellationToken ct)
    {
        scope.UseSystem();
        // Snapshot ids first so each message gets at most one attempt per run (retries happen on the next sweep).
        var ids = await filter(db.SmsMessages.Where(m => m.Status == SmsStatus.Queued && m.Attempts < SmsService.MaxAttempts))
            .OrderBy(m => m.CreatedAt).Select(m => m.Id).Take(SmsService.MaxBulkRecipients).ToListAsync(ct);

        foreach (var chunkIds in ids.Chunk(200))
        {
            var chunk = await db.SmsMessages.Where(m => chunkIds.Contains(m.Id) && m.Status == SmsStatus.Queued).ToListAsync(ct);
            foreach (var m in chunk) await sms.DeliverAsync(m, m.Body, ct);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Dispatched {Count} SMS messages ({Sent} accepted)", chunk.Count, chunk.Count(m => m.Status == SmsStatus.Sent));
            if (chunk.Count > 0 && chunk.All(m => m.Status != SmsStatus.Sent)) break; // provider down: leave the rest for the retry sweep
        }
    }
}
