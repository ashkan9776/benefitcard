using System.Globalization;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Settings;
using BenefitCard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Settings;

/// <summary>
/// Non-secret business settings editable by system admins. Secrets (JWT keys, SMS credentials, connection strings)
/// live only in environment configuration and are never exposed here.
/// </summary>
public sealed class SettingsService(IAppDbContext db, IAuditLogger audit, IRequestContext ctx, TimeProvider clock)
{
    public sealed record Definition(string Key, string Type, string Group, string Label, string Description, string Default, Func<string, bool> IsValid);

    public static class Keys
    {
        public const string CardValidityMonths = "cards.defaultValidityMonths";
        public const string MaxBulkCreate = "cards.maxBulkCreate";
        public const string SendOnAssignment = "notifications.sendOnAssignment";
        public const string SendOnActivation = "notifications.sendOnActivation";
        public const string ExpiryReminderDays = "notifications.expiryReminderDays";
        public const string SmsSignature = "sms.signature";
        public const string DisplayName = "system.displayName";
    }

    private static bool IsInt(string v, int min, int max) => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var i) && i >= min && i <= max;
    private static bool IsBool(string v) => v is "true" or "false";

    public static readonly IReadOnlyList<Definition> Definitions =
    [
        new(Keys.DisplayName, "string", "general", "نام سامانه", "عنوان نمایش داده‌شده در پیامک‌ها و گزارش‌ها", "سامانه کارت رفاهی", v => v.Length is > 0 and <= 80),
        new(Keys.CardValidityMonths, "int", "cards", "مدت اعتبار پیش‌فرض کارت (ماه)", "در صورت تعیین نشدن تاریخ انقضا هنگام صدور", "36", v => IsInt(v, 1, 120)),
        new(Keys.MaxBulkCreate, "int", "cards", "حداکثر تعداد صدور گروهی", "حداکثر تعداد کارت در هر درخواست صدور گروهی", "5000", v => IsInt(v, 1, 10000)),
        new(Keys.SendOnAssignment, "bool", "notifications", "پیامک هنگام تخصیص کارت", "ارسال خودکار پیامک به دارنده پس از تخصیص", "true", IsBool),
        new(Keys.SendOnActivation, "bool", "notifications", "پیامک هنگام فعال‌سازی", "ارسال خودکار پیامک پس از فعال شدن کارت", "true", IsBool),
        new(Keys.ExpiryReminderDays, "int", "notifications", "یادآوری انقضا (روز قبل)", "۰ یعنی غیرفعال", "30", v => IsInt(v, 0, 365)),
        new(Keys.SmsSignature, "string", "notifications", "امضای پیامک", "متن انتهای پیامک‌ها", "سامانه کارت رفاهی", v => v.Length <= 40),
    ];

    public async Task<string> GetAsync(string key, CancellationToken ct = default)
    {
        var def = Definitions.First(d => d.Key == key);
        var stored = await db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return stored ?? def.Default;
    }

    public async Task<int> GetIntAsync(string key, CancellationToken ct = default) => int.Parse(await GetAsync(key, ct), CultureInfo.InvariantCulture);
    public async Task<bool> GetBoolAsync(string key, CancellationToken ct = default) => await GetAsync(key, ct) == "true";

    public async Task<IReadOnlyList<SettingDto>> ListAsync(CancellationToken ct)
    {
        var stored = await db.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        return Definitions.Select(d => new SettingDto(d.Key, stored.GetValueOrDefault(d.Key, d.Default), d.Type, d.Group, d.Label, d.Description)).ToList();
    }

    public async Task<IReadOnlyList<SettingDto>> UpdateAsync(UpdateSettingsRequest req, CancellationToken ct)
    {
        var errors = new List<ApiErrorDetail>();
        foreach (var (key, value) in req.Values)
        {
            var def = Definitions.FirstOrDefault(d => d.Key == key);
            if (def is null) errors.Add(new(key, "تنظیم ناشناخته است."));
            else if (!def.IsValid(value.Trim())) errors.Add(new(key, "مقدار نامعتبر است."));
        }
        if (errors.Count > 0) throw new AppValidationException(errors);

        var existing = await db.SystemSettings.Where(s => req.Values.Keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, ct);
        var now = clock.GetUtcNow();
        var old = new Dictionary<string, string?>();
        foreach (var (key, raw) in req.Values)
        {
            var value = raw.Trim();
            if (existing.TryGetValue(key, out var s))
            {
                old[key] = s.Value;
                s.Value = value; s.UpdatedAt = now; s.UpdatedByUserId = ctx.UserId;
            }
            else
            {
                old[key] = null;
                db.SystemSettings.Add(new SystemSetting { Key = key, Value = value, UpdatedAt = now, UpdatedByUserId = ctx.UserId });
            }
        }
        audit.Add("settings.updated", "SystemSetting", null, null, old, req.Values);
        await db.SaveChangesAsync(ct);
        return await ListAsync(ct);
    }
}
