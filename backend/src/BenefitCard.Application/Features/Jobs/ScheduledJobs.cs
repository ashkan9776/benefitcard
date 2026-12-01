using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Features.Settings;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Application.Features.Jobs;

/// <summary>Daily: moves Active/Suspended cards past their expiration date to Expired. Idempotent.</summary>
public sealed class CardExpirationJob(IAppDbContext db, IDataScope scope, IAuditLogger audit, TimeProvider clock, ILogger<CardExpirationJob> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        scope.UseSystem();
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var total = 0;
        while (true)
        {
            var due = await db.Cards.Where(c => c.ExpirationDate < today && (c.Status == CardStatus.Active || c.Status == CardStatus.Suspended))
                .OrderBy(c => c.ExpirationDate).Take(500).ToListAsync(ct);
            if (due.Count == 0) break;
            foreach (var card in due)
            {
                card.ChangeStatus(CardStatus.Expired, now);
                audit.Add("card.status.changed", "Card", card.Id, card.CompanyId, null, new { status = CardStatus.Expired }, details: "automatic expiration");
            }
            await db.SaveChangesAsync(ct);
            total += due.Count;
        }
        if (total > 0) logger.LogInformation("Expired {Count} cards", total);
    }
}

/// <summary>Daily: one SMS per card that will expire within the configured number of days.</summary>
public sealed class ExpiryReminderJob(IAppDbContext db, IDataScope scope, SettingsService settings, SmsService sms, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken ct)
    {
        scope.UseSystem();
        var days = await settings.GetIntAsync(SettingsService.Keys.ExpiryReminderDays, ct);
        if (days <= 0) return;
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var horizon = today.AddDays(days);
        while (true)
        {
            var cards = await db.Cards.Where(c => c.Status == CardStatus.Active && c.AssignedUserId != null && c.ExpiryNotifiedAt == null
                    && c.ExpirationDate >= today && c.ExpirationDate <= horizon)
                .Take(200).ToListAsync(ct);
            if (cards.Count == 0) break;
            var ids = await sms.QueueForCardsAsync(cards, TemplateCodes.CardExpiryReminder, SmsCategory.Expiration, ct);
            foreach (var c in cards) c.MarkExpiryNotified(now);
            await db.SaveChangesAsync(ct);
            sms.EnqueueDispatch(ids);
        }
    }
}

/// <summary>
/// Pulls transactions and balances from the configured external providers. With no provider configured this
/// does nothing — the system never invents financial data. Deduplicates on (Source, ReferenceNumber).
/// </summary>
public sealed class CardDataSyncJob(
    IAppDbContext db, IDataScope scope, ITransactionProvider txProvider, IBalanceProvider balanceProvider,
    TimeProvider clock, ILogger<CardDataSyncJob> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        scope.UseSystem();
        if (!txProvider.IsConfigured && !balanceProvider.IsConfigured) return;

        var active = await db.Cards.Where(c => c.Status == CardStatus.Active || c.Status == CardStatus.Suspended)
            .Select(c => new { c.Id, c.SerialNumber, c.CompanyId, c.AssignedUserId }).ToListAsync(ct);
        if (active.Count == 0) return;
        var bySerial = active.ToDictionary(c => c.SerialNumber);
        var now = clock.GetUtcNow();

        if (txProvider.IsConfigured)
        {
            var since = await db.CardTransactions.Where(t => t.Source == txProvider.Name).MaxAsync(t => (DateTimeOffset?)t.TransactionDate, ct) ?? now.AddDays(-30);
            var incoming = await txProvider.FetchSinceAsync(since, bySerial.Keys, ct);
            var refs = incoming.Select(i => i.ReferenceNumber).Distinct().ToList();
            var known = new HashSet<string>();
            foreach (var chunk in refs.Chunk(1000))
                known.UnionWith(await db.CardTransactions.Where(t => t.Source == txProvider.Name && chunk.Contains(t.ReferenceNumber)).Select(t => t.ReferenceNumber).ToListAsync(ct));

            var added = 0;
            foreach (var x in incoming)
            {
                if (known.Contains(x.ReferenceNumber) || !bySerial.TryGetValue(x.CardSerial, out var card)) continue;
                db.CardTransactions.Add(new CardTransaction
                {
                    BenefitCardId = card.Id, CardSerialMasked = CardSerial.Mask(card.SerialNumber), CompanyId = card.CompanyId, UserId = card.AssignedUserId,
                    Amount = x.Amount, TransactionType = x.Type, Status = x.Status, TransactionDate = x.TransactionDate, MerchantName = x.MerchantName,
                    ReferenceNumber = x.ReferenceNumber, Source = txProvider.Name, IsSimulated = txProvider.IsSimulated, CreatedAt = now,
                });
                known.Add(x.ReferenceNumber);
                added++;
            }
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Transaction sync from {Provider}: {Added} new", txProvider.Name, added);
        }

        if (balanceProvider.IsConfigured)
        {
            foreach (var chunk in bySerial.Keys.Chunk(500))
            {
                var balances = await balanceProvider.GetBalancesAsync(chunk, ct);
                var map = balances.ToDictionary(b => b.CardSerial);
                var cards = await db.Cards.Where(c => chunk.Contains(c.SerialNumber)).ToListAsync(ct);
                foreach (var c in cards)
                    if (map.TryGetValue(c.SerialNumber, out var b)) c.UpdateBalance(b.Balance, balanceProvider.Name, balanceProvider.IsSimulated, b.AsOf);
                await db.SaveChangesAsync(ct);
            }
        }
    }
}

public sealed class SmsDeliveryStatusJob(IDataScope scope, SmsService sms)
{
    public async Task RunAsync(CancellationToken ct)
    {
        scope.UseSystem();
        await sms.RefreshDeliveryStatusAsync(ct);
    }
}

/// <summary>Removes expired OTP rows and long-dead sessions (data minimization). Audit logs are never touched.</summary>
public sealed class HousekeepingJob(IAppDbContext db, IDataScope scope, TimeProvider clock)
{
    public async Task RunAsync(CancellationToken ct)
    {
        scope.UseSystem();
        var now = clock.GetUtcNow();
        await db.OtpRequests.Where(o => o.CreatedAt < now.AddDays(-7)).ExecuteDeleteAsync(ct);
        await db.RefreshTokens.IgnoreQueryFilters().Where(t => t.ExpiresAt < now.AddDays(-30)).ExecuteDeleteAsync(ct);
        await db.UserSessions.IgnoreQueryFilters().Where(s => s.ExpiresAt < now.AddDays(-30) && !s.RefreshTokens.Any()).ExecuteDeleteAsync(ct);
    }
}
