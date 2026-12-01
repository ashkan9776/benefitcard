using BenefitCard.Application.Features.Notifications;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Infrastructure.Persistence.Seeding;

/// <summary>Idempotent reference data: permissions, built-in roles and their permission sets, system SMS templates.</summary>
public sealed class ReferenceDataSeeder(AppDbContext db, TimeProvider clock, ILogger<ReferenceDataSeeder> logger)
{
    private static readonly Dictionary<string, string> PermissionDescriptions = new()
    {
        [Permissions.CompaniesRead] = "مشاهده شرکت‌ها", [Permissions.CompaniesCreate] = "ایجاد شرکت", [Permissions.CompaniesUpdate] = "ویرایش و فعال/غیرفعال‌سازی شرکت",
        [Permissions.UsersRead] = "مشاهده کاربران", [Permissions.UsersCreate] = "ایجاد کاربر", [Permissions.UsersUpdate] = "ویرایش و غیرفعال‌سازی کاربر",
        [Permissions.UsersImport] = "ورود کاربران از اکسل", [Permissions.MembershipsManage] = "مدیریت عضویت‌ها", [Permissions.RolesAssign] = "تخصیص نقش‌های سیستمی",
        [Permissions.CardsRead] = "مشاهده کارت‌ها", [Permissions.CardsCreate] = "صدور کارت و تولید سریال", [Permissions.CardsAssign] = "تخصیص و آزادسازی کارت",
        [Permissions.CardsStatusUpdate] = "تغییر وضعیت کارت", [Permissions.TransactionsRead] = "مشاهده تراکنش‌ها", [Permissions.ReportsRead] = "مشاهده گزارش‌ها",
        [Permissions.ReportsExport] = "خروجی گزارش", [Permissions.SmsSend] = "ارسال پیامک", [Permissions.SmsRead] = "مشاهده پیامک‌ها",
        [Permissions.AuditRead] = "مشاهده لاگ ممیزی", [Permissions.SettingsManage] = "مدیریت تنظیمات", [Permissions.DashboardRead] = "داشبورد سیستم",
        [Permissions.CompanyDashboardRead] = "داشبورد شرکت", [Permissions.CompanyCardsRead] = "کارت‌های شرکت", [Permissions.CompanyMembersRead] = "کارکنان شرکت",
        [Permissions.CompanyTransactionsRead] = "تراکنش‌های شرکت", [Permissions.CompanyReportsRead] = "گزارش‌های شرکت", [Permissions.CompanyReportsExport] = "خروجی گزارش شرکت",
        [Permissions.CompanyMembersManage] = "مدیریت کارکنان شرکت (اعطای صریح)",
    };

    private static readonly string[] CompanyManagerPermissions =
    [
        Permissions.CompanyDashboardRead, Permissions.CompanyCardsRead, Permissions.CompanyMembersRead,
        Permissions.CompanyTransactionsRead, Permissions.CompanyReportsRead, Permissions.CompanyReportsExport,
    ];

    private static readonly (string Code, string Name, string Description, RoleScope Scope, string[] Perms)[] RoleDefs =
    [
        (RoleCodes.SystemAdmin, "مدیر سیستم", "دسترسی کامل سطح سیستم، مستقل از عضویت شرکت", RoleScope.System, Permissions.System),
        (RoleCodes.CompanyOwner, "مالک شرکت", "مشاهده داشبورد، کارت‌ها، کارکنان، تراکنش‌ها و گزارش‌های شرکت خود", RoleScope.Company, CompanyManagerPermissions),
        (RoleCodes.CompanyManager, "مدیر شرکت", "مشاهده داشبورد، کارت‌ها، کارکنان، تراکنش‌ها و گزارش‌های شرکت خود", RoleScope.Company, CompanyManagerPermissions),
        (RoleCodes.Employee, "کارمند / دارنده کارت", "فقط دسترسی به پنل شخصی", RoleScope.Company, []),
    ];

    private static readonly (string Code, string Name, SmsCategory Category, string Body)[] Templates =
    [
        (TemplateCodes.CardAssigned, "تخصیص کارت", SmsCategory.CardAssignment, "{name} عزیز، کارت رفاهی {card} از طرف {company} به شما تخصیص یافت.\n{signature}"),
        (TemplateCodes.CardActivated, "فعال‌سازی کارت", SmsCategory.CardActivation, "{name} عزیز، کارت رفاهی {card} فعال شد.\nتاریخ انقضا: {expiry}\n{signature}"),
        (TemplateCodes.CardInfo, "اطلاعات کارت", SmsCategory.CardInfo, "{name} عزیز\nکارت: {card}\nوضعیت: {status}\nانقضا: {expiry}\n{signature}"),
        (TemplateCodes.CardExpiryReminder, "یادآوری انقضا", SmsCategory.Expiration, "{name} عزیز، اعتبار کارت رفاهی {card} در تاریخ {expiry} به پایان می‌رسد.\n{signature}"),
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var perms = await db.Permissions.ToDictionaryAsync(p => p.Code, ct);
        foreach (var code in Permissions.System.Concat(Permissions.Company))
        {
            var scope = code.StartsWith("company.", StringComparison.Ordinal) ? RoleScope.Company : RoleScope.System;
            if (!perms.TryGetValue(code, out var p))
            {
                p = new Permission { Code = code, Description = PermissionDescriptions.GetValueOrDefault(code, code), Scope = scope };
                db.Permissions.Add(p);
                perms[code] = p;
            }
            else { p.Scope = scope; p.Description = PermissionDescriptions.GetValueOrDefault(code, p.Description); }
        }
        await db.SaveChangesAsync(ct);

        var roles = await db.Roles.Include(r => r.Permissions).ToDictionaryAsync(r => r.Code, ct);
        foreach (var def in RoleDefs)
        {
            if (!roles.TryGetValue(def.Code, out var role))
            {
                role = new Role { Code = def.Code };
                db.Roles.Add(role);
            }
            role.Name = def.Name; role.Description = def.Description; role.Scope = def.Scope;
            var wanted = def.Perms.Select(c => perms[c].Id).ToHashSet();
            foreach (var rp in role.Permissions.Where(rp => !wanted.Contains(rp.PermissionId)).ToList()) role.Permissions.Remove(rp);
            foreach (var pid in wanted.Where(pid => role.Permissions.All(rp => rp.PermissionId != pid)))
                role.Permissions.Add(new RolePermission { Role = role, PermissionId = pid });
        }
        await db.SaveChangesAsync(ct);

        var existingTemplates = await db.NotificationTemplates.Select(t => t.Code).ToListAsync(ct);
        foreach (var t in Templates.Where(t => !existingTemplates.Contains(t.Code)))
            db.NotificationTemplates.Add(new NotificationTemplate { Code = t.Code, Name = t.Name, Category = t.Category, Body = t.Body, IsSystem = true, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Reference data verified ({Permissions} permissions, {Roles} roles)", perms.Count, RoleDefs.Length);
    }
}

/// <summary>
/// Bootstraps the first system administrator from configuration (Seed__AdminMobile / Seed__AdminName).
/// There is no default administrator and no password: the admin signs in with OTP to that mobile number.
/// </summary>
public sealed class AdminBootstrapper(AppDbContext db, IConfiguration config, TimeProvider clock, ILogger<AdminBootstrapper> logger)
{
    public async Task RunAsync(CancellationToken ct = default)
    {
        var mobileRaw = config["Seed:AdminMobile"];
        if (string.IsNullOrWhiteSpace(mobileRaw)) return;
        if (!Domain.ValueObjects.MobileNumber.TryNormalize(mobileRaw, out var mobile))
        {
            logger.LogError("Seed:AdminMobile is not a valid mobile number; skipping admin bootstrap");
            return;
        }

        var user = await db.Users.IgnoreQueryFilters().Include(u => u.SystemRoles).FirstOrDefaultAsync(u => u.Mobile == mobile, ct);
        if (user is null)
        {
            user = User.Create(mobile, config["Seed:AdminName"] ?? "مدیر سیستم");
            db.Users.Add(user);
        }
        var adminRole = await db.Roles.FirstAsync(r => r.Code == RoleCodes.SystemAdmin, ct);
        if (user.SystemRoles.All(r => r.RoleId != adminRole.Id))
        {
            user.SystemRoles.Add(new UserSystemRole { UserId = user.Id, RoleId = adminRole.Id, GrantedAt = clock.GetUtcNow() });
            db.AuditLogs.Add(new AuditLog { Action = "user.system-roles.bootstrap", EntityType = "User", EntityId = user.Id.ToString(), Result = AuditResult.Success, Details = "Seed:AdminMobile", CreatedAt = clock.GetUtcNow() });
            logger.LogWarning("Granted SYSTEM_ADMIN to {Mobile} from configuration", Domain.ValueObjects.MobileNumber.Mask(mobile));
        }
        await db.SaveChangesAsync(ct);
    }
}
