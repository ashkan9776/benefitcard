using System.Security.Cryptography;
using System.Text;
using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Features.Settings;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Cards;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.Exceptions;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Application.Features.Cards;

/// <summary>System-admin card commands: issuance, assignment, lifecycle. All multi-card operations are all-or-nothing.</summary>
public sealed class CardService(
    IAppDbContext db, IAuditLogger audit, IRequestContext ctx, SettingsService settings, SmsService sms,
    ICardIssuerProvider issuer, ISecretHasher hasher, CardQueries queries, IReportRenderer renderer,
    TimeProvider clock, ILogger<CardService> logger)
{
    public const int MaxCardsPerOperation = 1000;

    // ------------------------------------------------------------ issuance

    public async Task<CardDetailDto> CreateAsync(CreateCardRequest req, CancellationToken ct)
    {
        var result = await GenerateAsync(1, req.ExpirationDate, req.CompanyId, req.Label, null, ct);
        return await queries.GetAsync(CardArea.Admin, result.Cards[0].Id, ct);
    }

    public async Task<BulkCreateCardsResult> BulkCreateAsync(BulkCreateCardsRequest req, CancellationToken ct)
    {
        var max = await settings.GetIntAsync(SettingsService.Keys.MaxBulkCreate, ct);
        if (req.Quantity < 1 || req.Quantity > max) throw new AppValidationException("quantity", $"تعداد باید بین ۱ و {max} باشد.");
        return await GenerateAsync(req.Quantity, req.ExpirationDate, req.CompanyId, req.Label, req.IdempotencyKey.Trim(), ct);
    }

    private async Task<BulkCreateCardsResult> GenerateAsync(int quantity, DateOnly? expiration, Guid? companyId, string? label, string? idempotencyKey, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var exp = expiration ?? today.AddMonths(await settings.GetIntAsync(SettingsService.Keys.CardValidityMonths, ct));
        if (exp <= today) throw new AppValidationException("expirationDate", "تاریخ انقضا باید در آینده باشد.");
        if (companyId is { } cid && !await db.Companies.AnyAsync(c => c.Id == cid && c.IsActive, ct))
            throw new AppValidationException("companyId", "شرکت یافت نشد یا غیرفعال است.");
        label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();

        var key = idempotencyKey ?? $"single:{Guid.CreateVersion7():N}";
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{quantity}|{exp:O}|{companyId}|{label}")));

        // Idempotent replay: same key + same parameters returns the original batch; different parameters is a conflict.
        if (await db.CardBatches.AsNoTracking().FirstOrDefaultAsync(b => b.IdempotencyKey == key, ct) is { } existing)
            return await ReplayAsync(existing, fingerprint, ct);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await db.InTransactionAsync(async tx =>
                {
                    var batch = new CardBatch
                    {
                        IdempotencyKey = key, Quantity = quantity, ExpirationDate = exp, CompanyId = companyId, Label = label,
                        CreatedByUserId = ctx.RequireUserId(), CreatedAt = clock.GetUtcNow(), RequestFingerprint = fingerprint,
                    };
                    db.CardBatches.Add(batch);

                    var serials = await AllocateSerialsAsync(quantity, tx);
                    var cards = serials.Select(s => Card.Create(s, exp, batch.Id, label)).ToList();
                    foreach (var card in cards)
                    {
                        if (companyId is { } c) card.AssignToCompany(c);
                        db.Cards.Add(card);
                        if (companyId is { } c2)
                            db.CardAssignmentHistory.Add(History(card.Id, AssignmentAction.AssignedToCompany, c2, null, null, null, "issued to company"));
                    }

                    audit.Add("cards.serials.generated", "CardBatch", batch.Id, companyId, null,
                        new { quantity, expirationDate = exp, companyId, label, idempotencyKey = idempotencyKey is null ? null : key });
                    await db.SaveChangesAsync(tx);
                    return new BulkCreateCardsResult(batch.Id, quantity, false, exp, companyId, cards.Select(c => new GeneratedCardDto(c.Id, c.SerialNumber)).ToList());
                }, ct);
            }
            catch (Exception ex) when (db.IsUniqueViolation(ex) && attempt < 3)
            {
                // Either a serial collided with a concurrent insert, or a concurrent request used the same idempotency key.
                logger.LogWarning("Unique violation while generating cards (attempt {Attempt}); retrying", attempt);
                if (await db.CardBatches.AsNoTracking().FirstOrDefaultAsync(b => b.IdempotencyKey == key, ct) is { } raced)
                    return await ReplayAsync(raced, fingerprint, ct);
            }
        }
    }

    private async Task<BulkCreateCardsResult> ReplayAsync(CardBatch batch, string fingerprint, CancellationToken ct)
    {
        if (batch.RequestFingerprint != fingerprint)
            throw new ConflictException("IDEMPOTENCY_KEY_REUSED", "این کلید یکتایی قبلاً با پارامترهای متفاوت استفاده شده است.");
        var cards = await db.Cards.AsNoTracking().Where(c => c.BatchId == batch.Id).OrderBy(c => c.CreatedAt)
            .Select(c => new GeneratedCardDto(c.Id, c.SerialNumber)).ToListAsync(ct);
        return new BulkCreateCardsResult(batch.Id, batch.Quantity, true, batch.ExpirationDate, batch.CompanyId, cards);
    }

    /// <summary>Random serials, de-duplicated in memory and against the database; the unique index is the final guard.</summary>
    private async Task<List<string>> AllocateSerialsAsync(int count, CancellationToken ct)
    {
        var result = new HashSet<string>(count);
        while (result.Count < count)
        {
            var candidates = new HashSet<string>();
            while (candidates.Count < count - result.Count) { var s = CardSerial.Generate(); if (!result.Contains(s)) candidates.Add(s); }
            foreach (var chunk in candidates.Chunk(1000))
            {
                var taken = await db.Cards.IgnoreQueryFilters().Where(c => chunk.Contains(c.SerialNumber)).Select(c => c.SerialNumber).ToListAsync(ct);
                foreach (var s in chunk.Except(taken)) result.Add(s);
            }
        }
        return result.ToList();
    }

    public async Task<PagedResult<CardBatchDto>> BatchesAsync(PageQuery q, CancellationToken ct) =>
        await db.CardBatches.AsNoTracking().OrderByDescending(b => b.CreatedAt)
            .Select(b => new CardBatchDto(b.Id, b.Quantity, b.ExpirationDate, b.CompanyId,
                db.Companies.Where(c => c.Id == b.CompanyId).Select(c => c.Name).FirstOrDefault(), b.Label,
                db.Users.Where(u => u.Id == b.CreatedByUserId).Select(u => u.FullName).FirstOrDefault() ?? "", b.CreatedAt))
            .ToPagedAsync(q, ct);

    public async Task<RenderedFile> ExportBatchAsync(Guid batchId, string format, CancellationToken ct)
    {
        var batch = await db.CardBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == batchId, ct) ?? throw new NotFoundException("batch", batchId);
        var cards = await db.Cards.AsNoTracking().Where(c => c.BatchId == batchId).OrderBy(c => c.CreatedAt)
            .Select(c => new { c.SerialNumber, c.Status, c.ExpirationDate, Company = c.Company != null ? c.Company.Name : null }).ToListAsync(ct);
        var doc = new TabularDocument($"سریال‌های صادرشده ({cards.Count} کارت)",
            [new("index", "ردیف", ColumnKind.Number), new("serial", "شماره سریال"), new("status", "وضعیت"), new("expiry", "تاریخ انقضا", ColumnKind.Date), new("company", "شرکت")],
            cards.Select((c, i) => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
            {
                ["index"] = i + 1, ["serial"] = CardSerial.Format(c.SerialNumber), ["status"] = SmsService.StatusLabel(c.Status),
                ["expiry"] = c.ExpirationDate, ["company"] = c.Company,
            }).ToList(),
            [new("شناسه دسته", batchId.ToString()), new("تاریخ صدور", Jalali.FormatDateTime(batch.CreatedAt))]);
        audit.Add("cards.batch.exported", "CardBatch", batchId, batch.CompanyId, details: format);
        await db.SaveChangesAsync(ct);
        return format == "pdf" ? renderer.RenderPdf(doc, $"card-batch-{batchId:N}") : renderer.RenderExcel(doc, $"card-batch-{batchId:N}");
    }

    // ------------------------------------------------------------ assignment

    public async Task<BulkCardOperationResult> AssignAsync(AssignCardsRequest req, CancellationToken ct)
    {
        var ids = ValidateIds(req.CardIds);
        var company = await db.Companies.FirstOrDefaultAsync(c => c.Id == req.CompanyId, ct) ?? throw new NotFoundException("company", req.CompanyId);
        if (!company.IsActive) throw new ConflictException("COMPANY_INACTIVE", "شرکت غیرفعال است.");

        User? user = null;
        if (req.UserId is { } uid)
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == uid, ct) ?? throw new NotFoundException("user", uid);
            if (!user.IsActive) throw new ConflictException("USER_INACTIVE", "کاربر غیرفعال است.");
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            var isMember = await db.CompanyMemberships.AnyAsync(m => m.UserId == uid && m.CompanyId == company.Id && m.IsActive
                && m.StartDate <= today && (m.EndDate == null || m.EndDate >= today), ct);
            if (!isMember) throw new ConflictException("NOT_A_MEMBER", "کاربر عضو فعال این شرکت نیست.");
        }

        var assigned = await db.InTransactionAsync(async tx =>
        {
            var cards = await db.Cards.Where(c => ids.Contains(c.Id)).ToListAsync(tx);
            if (cards.Count != ids.Count) throw new NotFoundException("card");

            var errors = new List<ApiErrorDetail>();
            foreach (var card in cards)
            {
                var prevCompany = card.CompanyId;
                var prevUser = card.AssignedUserId;
                try
                {
                    if (user is null) card.AssignToCompany(company.Id); else card.AssignToUser(company.Id, user.Id);
                }
                catch (DomainException ex) { errors.Add(new ApiErrorDetail(card.Id.ToString(), ex.Message)); continue; }

                if (prevCompany != card.CompanyId)
                    db.CardAssignmentHistory.Add(History(card.Id, AssignmentAction.AssignedToCompany, card.CompanyId, null, prevCompany, prevUser, req.Reason));
                if (user is not null && prevUser != card.AssignedUserId)
                    db.CardAssignmentHistory.Add(History(card.Id, AssignmentAction.AssignedToUser, card.CompanyId, user.Id, prevCompany, prevUser, req.Reason));
                audit.Add("card.assigned", "Card", card.Id, company.Id, new { companyId = prevCompany, userId = prevUser },
                    new { companyId = card.CompanyId, userId = card.AssignedUserId }, details: req.Reason);
            }
            if (errors.Count > 0) throw new ConflictException(DomainErrors.CardNotAssignable, "برخی کارت‌ها قابل تخصیص نیستند. هیچ تغییری اعمال نشد.", errors);
            await db.SaveChangesAsync(tx);
            return cards;
        }, ct);

        if (user is not null && await settings.GetBoolAsync(SettingsService.Keys.SendOnAssignment, ct))
            await NotifyAsync(assigned, TemplateCodes.CardAssigned, SmsCategory.CardAssignment, ct);
        return new BulkCardOperationResult(assigned.Count, assigned.Select(c => c.Id).ToList());
    }

    public async Task<BulkCardOperationResult> UnassignAsync(UnassignCardsRequest req, CancellationToken ct)
    {
        var ids = ValidateIds(req.CardIds);
        if (req.Scope is not ("user" or "company")) throw new AppValidationException("scope", "محدوده باید user یا company باشد.");

        var cards = await db.InTransactionAsync(async tx =>
        {
            var list = await db.Cards.Where(c => ids.Contains(c.Id)).ToListAsync(tx);
            if (list.Count != ids.Count) throw new NotFoundException("card");
            var errors = new List<ApiErrorDetail>();
            foreach (var card in list)
            {
                var prevCompany = card.CompanyId;
                var prevUser = card.AssignedUserId;
                try
                {
                    if (req.Scope == "user") card.UnassignUser(); else card.UnassignCompany();
                }
                catch (DomainException ex) { errors.Add(new ApiErrorDetail(card.Id.ToString(), ex.Message)); continue; }

                if (prevUser is not null)
                    db.CardAssignmentHistory.Add(History(card.Id, AssignmentAction.UnassignedFromUser, prevCompany, prevUser, prevCompany, prevUser, req.Reason));
                if (req.Scope == "company" && prevCompany is not null)
                    db.CardAssignmentHistory.Add(History(card.Id, AssignmentAction.UnassignedFromCompany, prevCompany, null, prevCompany, prevUser, req.Reason));
                audit.Add("card.unassigned", "Card", card.Id, prevCompany, new { companyId = prevCompany, userId = prevUser },
                    new { companyId = card.CompanyId, userId = card.AssignedUserId }, details: req.Reason);
            }
            if (errors.Count > 0) throw new ConflictException(DomainErrors.CardNotUnassignable, "برخی کارت‌ها قابل آزادسازی نیستند. هیچ تغییری اعمال نشد.", errors);
            await db.SaveChangesAsync(tx);
            return list;
        }, ct);
        return new BulkCardOperationResult(cards.Count, cards.Select(c => c.Id).ToList());
    }

    // ------------------------------------------------------------ lifecycle

    public async Task<CardDetailDto> ChangeStatusAsync(Guid id, ChangeCardStatusRequest req, CancellationToken ct)
    {
        var card = await db.Cards.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("card", id);
        if (!string.IsNullOrWhiteSpace(req.RowVersion)) db.SetOriginalRowVersion(card, RowVersions.Decode(req.RowVersion));
        var old = card.Status;
        if (old == req.Status) return await queries.GetAsync(CardArea.Admin, id, ct);

        if (req.Status == CardStatus.Active && card.AssignedUserId is { } holder && card.CompanyId is { } cid)
        {
            // The holder must still be an effective member when the card goes live.
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            var ok = await db.CompanyMemberships.AnyAsync(m => m.UserId == holder && m.CompanyId == cid && m.IsActive && m.User.IsActive
                && m.Company.IsActive && m.StartDate <= today && (m.EndDate == null || m.EndDate >= today), ct);
            if (!ok) throw new ConflictException("NOT_A_MEMBER", "دارنده کارت عضو فعال شرکت نیست.");
        }

        try { card.ChangeStatus(req.Status, clock.GetUtcNow()); }
        catch (DomainException ex)
        {
            await audit.WriteNowAsync("card.status.rejected", "Card", id, card.CompanyId, new { status = old }, new { status = req.Status },
                AuditResult.Failure, ex.Code, ct: ct);
            throw;
        }

        if (req.Status == CardStatus.Active && card.CardNumberMasked is null && issuer.IsConfigured)
        {
            var issued = await issuer.IssueAsync(card.SerialNumber, ct);
            if (issued is not null) card.SetIssuerCardNumber(issued.Masked, hasher.Hash(issued.Pan));
        }

        audit.Add("card.status.changed", "Card", id, card.CompanyId, new { status = old }, new { status = req.Status }, details: req.Reason);
        await db.SaveChangesAsync(ct);

        if (req.Status == CardStatus.Active && await settings.GetBoolAsync(SettingsService.Keys.SendOnActivation, ct))
            await NotifyAsync([card], TemplateCodes.CardActivated, SmsCategory.CardActivation, ct);
        return await queries.GetAsync(CardArea.Admin, id, ct);
    }

    public async Task<int> SendCardSmsAsync(Guid id, SendCardSmsRequest req, CancellationToken ct)
    {
        var card = await db.Cards.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException("card", id);
        if (card.AssignedUserId is null) throw new ConflictException(DomainErrors.CardRequiresHolder, "کارت دارنده ندارد.");
        var template = string.IsNullOrWhiteSpace(req.TemplateCode) ? TemplateCodes.CardInfo : req.TemplateCode;
        var ids = await sms.QueueForCardsAsync([card], template, SmsCategory.CardInfo, ct);
        if (ids.Count == 0) throw new ConflictException("SMS_NOT_QUEUED", "ارسال پیامک ممکن نیست (قالب یا دارنده نامعتبر).");
        audit.Add("card.sms.sent", "Card", id, card.CompanyId, details: template);
        await db.SaveChangesAsync(ct);
        sms.EnqueueDispatch(ids);
        return ids.Count;
    }

    private async Task NotifyAsync(IReadOnlyList<Card> cards, string template, SmsCategory category, CancellationToken ct)
    {
        try
        {
            var ids = await sms.QueueForCardsAsync(cards, template, category, ct);
            await db.SaveChangesAsync(ct);
            sms.EnqueueDispatch(ids);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Notification failure must never roll back or fail the business operation that already committed.
            logger.LogError(ex, "Failed to queue {Template} notifications", template);
        }
    }

    private CardAssignmentHistory History(Guid cardId, AssignmentAction action, Guid? companyId, Guid? userId, Guid? prevCompany, Guid? prevUser, string? reason) => new()
    {
        CardId = cardId, Action = action, CompanyId = companyId, UserId = userId, PreviousCompanyId = prevCompany,
        PreviousUserId = prevUser, ActorUserId = ctx.RequireUserId(), Reason = reason, CreatedAt = clock.GetUtcNow(),
    };

    private static List<Guid> ValidateIds(IReadOnlyList<Guid>? ids)
    {
        var list = (ids ?? []).Distinct().ToList();
        if (list.Count == 0) throw new AppValidationException("cardIds", "هیچ کارتی انتخاب نشده است.");
        if (list.Count > MaxCardsPerOperation) throw new AppValidationException("cardIds", $"حداکثر {MaxCardsPerOperation} کارت در هر عملیات.");
        return list;
    }
}
