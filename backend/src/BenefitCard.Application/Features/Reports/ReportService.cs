using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts.Reports;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Features.Reports;

/// <summary>
/// Report center. Each report is defined once and runs in either the Admin area (system-wide, optional company filter)
/// or the Company area (pinned to the caller's company; any client-supplied CompanyId is ignored).
/// Preview and export go through the same code path, so exports can never see more than the screen.
/// </summary>
public sealed class ReportService(
    IAppDbContext db, IRequestContext ctx, CardQueries cards, TransactionQueries transactions,
    IReportRenderer renderer, IAuditLogger audit, TimeProvider clock)
{
    private sealed record Def(string Code, string Title, string Description, string[] Filters, bool Company, ReportColumn[] Columns);

    private static readonly ReportColumn[] CardColumns =
    [
        new("serial", "شماره کارت"), new("status", "وضعیت", ColumnKind.Status), new("company", "شرکت"), new("holder", "دارنده"),
        new("mobile", "موبایل"), new("expiry", "تاریخ انقضا", ColumnKind.Date), new("balance", "مانده", ColumnKind.Money), new("createdAt", "تاریخ صدور", ColumnKind.DateTime),
    ];

    private static readonly Def[] Defs =
    [
        new("summary", "خلاصه وضعیت", "شاخص‌های کلیدی کارت‌ها و تراکنش‌ها", ["from", "to", "companyId"], true,
            [new("metric", "شاخص"), new("value", "مقدار", ColumnKind.Number)]),
        new("companies", "گزارش شرکت‌ها", "فهرست شرکت‌ها با تعداد کارت و اعضا", ["status", "search"], false,
            [new("name", "نام شرکت"), new("type", "نوع"), new("nationalId", "شناسه ملی"), new("owner", "مدیر"), new("mobile", "موبایل"),
             new("cards", "تعداد کارت", ColumnKind.Number), new("members", "اعضای فعال", ColumnKind.Number), new("status", "وضعیت", ColumnKind.Status), new("createdAt", "تاریخ ثبت", ColumnKind.DateTime)]),
        new("cards", "گزارش کارت‌ها", "کارت‌ها به تفکیک وضعیت، شرکت و دارنده", ["companyId", "status", "from", "to", "userId", "search"], true, CardColumns),
        new("assignments", "گزارش تخصیص کارت", "تاریخچه تخصیص و آزادسازی کارت‌ها", ["companyId", "from", "to", "userId"], true,
            [new("date", "تاریخ", ColumnKind.DateTime), new("action", "عملیات"), new("serial", "کارت"), new("company", "شرکت"), new("user", "دارنده"), new("actor", "انجام‌دهنده"), new("reason", "توضیح")]),
        new("transactions", "گزارش تراکنش‌ها", "تراکنش‌های کارت با فیلتر تاریخ، نوع و وضعیت", ["companyId", "from", "to", "userId", "type", "status", "search"], true,
            [new("date", "تاریخ", ColumnKind.DateTime), new("reference", "شماره مرجع"), new("card", "کارت"), new("company", "شرکت"), new("user", "دارنده"),
             new("type", "نوع"), new("status", "وضعیت", ColumnKind.Status), new("amount", "مبلغ", ColumnKind.Money), new("merchant", "پذیرنده"), new("source", "منبع")]),
        new("balances", "گزارش مانده کارت‌ها", "آخرین مانده دریافت‌شده برای کارت‌های فعال و مسدود", ["companyId", "userId"], true,
            [new("serial", "کارت"), new("holder", "دارنده"), new("company", "شرکت"), new("status", "وضعیت", ColumnKind.Status), new("balance", "مانده", ColumnKind.Money), new("asOf", "زمان به‌روزرسانی", ColumnKind.DateTime), new("source", "منبع")]),
        new("expired-cards", "گزارش انقضای کارت‌ها", "کارت‌های منقضی یا در آستانه انقضا (بر اساس بازه تاریخ انقضا)", ["companyId", "from", "to"], true, CardColumns),
        new("suspended-cards", "گزارش کارت‌های مسدود", "کارت‌های در وضعیت مسدود موقت", ["companyId"], true, CardColumns),
        new("members", "گزارش کارکنان", "اعضای شرکت با نقش و تعداد کارت", ["status", "search"], true,
            [new("name", "نام"), new("mobile", "موبایل"), new("employeeCode", "کد پرسنلی"), new("role", "نقش"), new("cards", "تعداد کارت", ColumnKind.Number), new("status", "وضعیت", ColumnKind.Status), new("startDate", "تاریخ شروع", ColumnKind.Date)]),
        new("users", "گزارش کاربران", "کاربران سامانه با عضویت و کارت", ["status", "companyId", "search"], false,
            [new("name", "نام"), new("mobile", "موبایل"), new("nationalCode", "کد ملی"), new("memberships", "عضویت فعال", ColumnKind.Number), new("cards", "کارت", ColumnKind.Number),
             new("status", "وضعیت", ColumnKind.Status), new("lastLogin", "آخرین ورود", ColumnKind.DateTime), new("createdAt", "تاریخ ثبت", ColumnKind.DateTime)]),
        new("sms", "گزارش پیامک‌ها", "پیامک‌های ارسالی و وضعیت تحویل", ["from", "to", "status", "companyId", "search"], false,
            [new("date", "تاریخ", ColumnKind.DateTime), new("mobile", "موبایل"), new("category", "دسته"), new("status", "وضعیت", ColumnKind.Status), new("provider", "سرویس‌دهنده"), new("body", "متن")]),
        new("audit", "گزارش رویدادهای امنیتی", "لاگ ممیزی عملیات حساس", ["from", "to", "companyId", "userId", "search"], false,
            [new("date", "تاریخ", ColumnKind.DateTime), new("actor", "کاربر"), new("action", "عملیات"), new("entity", "موجودیت"), new("company", "شرکت"), new("result", "نتیجه", ColumnKind.Status), new("ip", "IP")]),
    ];

    public IReadOnlyList<ReportDefinitionDto> Definitions(CardArea area) =>
        Defs.Where(d => area == CardArea.Admin ? d.Code != "members" : d.Company)
            .Select(d => new ReportDefinitionDto(d.Code, d.Title, d.Description, area == CardArea.Company ? d.Filters.Where(f => f != "companyId").ToList() : d.Filters))
            .ToList();

    public async Task<ReportResultDto> RunAsync(CardArea area, string code, ReportQuery q, CancellationToken ct)
    {
        var def = Find(area, code);
        var (page, size) = Paging.Normalize(q);
        var filters = new ReportFilters(q.From, q.To, q.CompanyId, q.UserId, q.Status, q.Type, q.Search);
        var (total, rows, simulated) = await ExecuteAsync(area, def, filters, (page - 1) * size, size, ct);
        audit.Add("report.generated", "Report", code, ctx.CompanyId, details: area.ToString());
        await db.SaveChangesAsync(ct);
        return new ReportResultDto(def.Code, def.Title, def.Columns.Select(c => new ReportColumnDto(c.Key, c.Title, c.Kind.ToString().ToLowerInvariant())).ToList(),
            rows, page, size, total, clock.GetUtcNow(), simulated);
    }

    public async Task<RenderedFile> ExportAsync(CardArea area, ExportReportRequest req, CancellationToken ct)
    {
        var def = Find(area, req.ReportCode);
        var format = req.Format?.ToLowerInvariant();
        if (format is not ("xlsx" or "pdf")) throw new AppValidationException("format", "قالب خروجی باید xlsx یا pdf باشد.");
        var filters = req.Filters ?? new ReportFilters(null, null, null, null, null, null, null);
        var (total, rows, simulated) = await ExecuteAsync(area, def, filters, 0, Paging.MaxExportRows, ct);
        if (total > Paging.MaxExportRows)
            throw new AppValidationException("filters", $"تعداد ردیف‌ها ({total}) بیش از حد مجاز خروجی ({Paging.MaxExportRows}) است. بازه را محدودتر کنید.");

        var meta = new List<KeyValuePair<string, string>>
        {
            new("تاریخ تهیه", Jalali.FormatDateTime(clock.GetUtcNow())),
            new("تعداد ردیف", total.ToString()),
        };
        if (area == CardArea.Company) meta.Add(new("شرکت", await db.Companies.Where(c => c.Id == ctx.CompanyId).Select(c => c.Name).FirstAsync(ct)));
        if (filters.From is { } f) meta.Add(new("از تاریخ", Jalali.FormatDate(f)));
        if (filters.To is { } t) meta.Add(new("تا تاریخ", Jalali.FormatDate(t)));
        if (simulated) meta.Add(new("توجه", "شامل داده‌های شبیه‌سازی‌شده (غیرواقعی)"));

        var doc = new TabularDocument(def.Title, def.Columns, rows, meta);
        audit.Add("report.exported", "Report", def.Code, ctx.CompanyId, null, new { format, filters, rows = total }, details: area.ToString());
        await db.SaveChangesAsync(ct);
        var name = $"{def.Code}-{DateTime.UtcNow:yyyyMMddHHmm}";
        return format == "pdf" ? renderer.RenderPdf(doc, name) : renderer.RenderExcel(doc, name);
    }

    private static Def Find(CardArea area, string code)
    {
        var def = Defs.FirstOrDefault(d => d.Code == code);
        if (def is null || (area == CardArea.Company && !def.Company) || (area == CardArea.Admin && def.Code == "members"))
            throw new NotFoundException("report", code);
        return def;
    }

    private async Task<(int Total, List<IReadOnlyDictionary<string, object?>> Rows, bool Simulated)> ExecuteAsync(
        CardArea area, Def def, ReportFilters f, int skip, int take, CancellationToken ct)
    {
        // In the company area the company is ALWAYS the caller's validated context.
        var companyFilter = area == CardArea.Admin ? f.CompanyId : ctx.RequireCompanyId();
        var admin = area == CardArea.Admin;
        DateTimeOffset? from = f.From is { } fd ? new DateTimeOffset(fd.ToDateTime(TimeOnly.MinValue), Jalali.IranOffset) : null;
        DateTimeOffset? to = f.To is { } td ? new DateTimeOffset(td.AddDays(1).ToDateTime(TimeOnly.MinValue), Jalali.IranOffset) : null;
        var search = Paging.CleanSearch(f.Search);

        switch (def.Code)
        {
            case "summary":
            {
                var c = cards.Scoped(area); var t = transactions.Scoped(area);
                if (companyFilter is { } cf) { c = c.Where(x => x.CompanyId == cf); t = t.Where(x => x.CompanyId == cf); }
                if (from is { } a) t = t.Where(x => x.TransactionDate >= a);
                if (to is { } b) t = t.Where(x => x.TransactionDate < b);
                var completedPurchases = t.Where(x => x.TransactionType == TransactionType.Purchase && x.Status == TransactionStatus.Completed);
                var rows = new List<(string, object?)>
                {
                    ("کل کارت‌ها", await c.CountAsync(ct)),
                    ("کارت‌های فعال", await c.CountAsync(x => x.Status == CardStatus.Active, ct)),
                    ("کارت‌های مسدود", await c.CountAsync(x => x.Status == CardStatus.Suspended, ct)),
                    ("کارت‌های منقضی", await c.CountAsync(x => x.Status == CardStatus.Expired, ct)),
                    ("کارت‌های بدون دارنده", await c.CountAsync(x => x.AssignedUserId == null, ct)),
                    ("تعداد تراکنش", await t.CountAsync(ct)),
                    ("مبلغ خرید (تکمیل‌شده)", await completedPurchases.SumAsync(x => (decimal?)x.Amount, ct) ?? 0),
                    ("مجموع مانده‌های معلوم", await c.Where(x => x.Balance != null).SumAsync(x => x.Balance, ct) ?? 0),
                };
                return (rows.Count, rows.Select(r => Row(("metric", r.Item1), ("value", r.Item2))).ToList(), await t.AnyAsync(x => x.IsSimulated, ct));
            }
            case "companies":
            {
                var q = db.Companies.AsNoTracking().AsQueryable();
                if (f.Status is "active") q = q.Where(x => x.IsActive); else if (f.Status is "inactive") q = q.Where(x => !x.IsActive);
                if (search is not null) q = q.Where(x => x.Name.Contains(search) || x.NationalId.Contains(search));
                var total = await q.CountAsync(ct);
                var data = await q.OrderBy(x => x.Name).Skip(skip).Take(take).Select(x => new
                {
                    x.Name, x.CompanyType, x.NationalId, Owner = x.Owner != null ? x.Owner.FullName : null, x.Mobile,
                    Cards = db.Cards.Count(k => k.CompanyId == x.Id), Members = x.Memberships.Count(m => m.IsActive), x.IsActive, x.CreatedAt,
                }).ToListAsync(ct);
                return (total, data.Select(x => Row(("name", x.Name), ("type", x.CompanyType == CompanyType.Legal ? "حقوقی" : "حقیقی"), ("nationalId", x.NationalId),
                    ("owner", x.Owner), ("mobile", x.Mobile), ("cards", x.Cards), ("members", x.Members), ("status", x.IsActive ? "فعال" : "غیرفعال"), ("createdAt", x.CreatedAt))).ToList(), false);
            }
            case "cards" or "expired-cards" or "suspended-cards" or "balances":
            {
                var q = cards.Scoped(area);
                if (companyFilter is { } cf) q = q.Where(x => x.CompanyId == cf);
                if (f.UserId is { } u) q = q.Where(x => x.AssignedUserId == u);
                var expiryFrom = f.From; var expiryTo = f.To;
                switch (def.Code)
                {
                    case "cards":
                        if (Enum.TryParse<CardStatus>(f.Status, true, out var st)) q = q.Where(x => x.Status == st);
                        if (from is { } a) q = q.Where(x => x.CreatedAt >= a);
                        if (to is { } b) q = q.Where(x => x.CreatedAt < b);
                        if (search is not null) q = cards.Filter(q, area, new Contracts.Cards.CardListQuery { Search = search });
                        break;
                    case "expired-cards":
                        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
                        q = expiryFrom is null && expiryTo is null
                            ? q.Where(x => x.Status == CardStatus.Expired || x.ExpirationDate < today)
                            : q.Where(x => (expiryFrom == null || x.ExpirationDate >= expiryFrom) && (expiryTo == null || x.ExpirationDate <= expiryTo));
                        break;
                    case "suspended-cards":
                        q = q.Where(x => x.Status == CardStatus.Suspended);
                        break;
                    case "balances":
                        q = q.Where(x => x.Status == CardStatus.Active || x.Status == CardStatus.Suspended);
                        break;
                }
                var total = await q.CountAsync(ct);
                var ordered = def.Code == "expired-cards" ? q.OrderBy(x => x.ExpirationDate) : q.OrderByDescending(x => x.CreatedAt);
                var data = await ordered.Skip(skip).Take(take).Select(x => new
                {
                    x.SerialNumber, x.Status, Company = x.Company != null ? x.Company.Name : null,
                    Holder = x.AssignedUser != null ? x.AssignedUser.FullName : null, Mobile = x.AssignedUser != null ? x.AssignedUser.Mobile : null,
                    x.ExpirationDate, x.Balance, x.BalanceUpdatedAt, x.BalanceSource, x.IsBalanceSimulated, x.CreatedAt,
                }).ToListAsync(ct);
                var simulated = data.Any(x => x.IsBalanceSimulated);
                return (total, data.Select(x =>
                {
                    var serial = admin ? CardSerial.Format(x.SerialNumber) : CardSerial.Mask(x.SerialNumber);
                    return def.Code == "balances"
                        ? Row(("serial", serial), ("holder", x.Holder), ("company", x.Company), ("status", SmsService.StatusLabel(x.Status)),
                            ("balance", x.Balance), ("asOf", x.BalanceUpdatedAt), ("source", x.BalanceSource ?? "نامشخص"))
                        : Row(("serial", serial), ("status", SmsService.StatusLabel(x.Status)), ("company", x.Company), ("holder", x.Holder), ("mobile", x.Mobile),
                            ("expiry", x.ExpirationDate), ("balance", x.Balance), ("createdAt", x.CreatedAt));
                }).ToList(), simulated);
            }
            case "assignments":
            {
                var q = db.CardAssignmentHistory.AsNoTracking().AsQueryable();
                if (companyFilter is { } cf) q = q.Where(x => x.CompanyId == cf);
                if (f.UserId is { } u) q = q.Where(x => x.UserId == u);
                if (from is { } a) q = q.Where(x => x.CreatedAt >= a);
                if (to is { } b) q = q.Where(x => x.CreatedAt < b);
                var total = await q.CountAsync(ct);
                var data = await q.OrderByDescending(x => x.CreatedAt).Skip(skip).Take(take).Select(x => new
                {
                    x.CreatedAt, x.Action,
                    Serial = db.Cards.IgnoreQueryFilters().Where(k => k.Id == x.CardId).Select(k => k.SerialNumber).FirstOrDefault(),
                    Company = db.Companies.IgnoreQueryFilters().Where(k => k.Id == x.CompanyId).Select(k => k.Name).FirstOrDefault(),
                    User = db.Users.IgnoreQueryFilters().Where(k => k.Id == x.UserId).Select(k => k.FullName).FirstOrDefault(),
                    Actor = db.Users.IgnoreQueryFilters().Where(k => k.Id == x.ActorUserId).Select(k => k.FullName).FirstOrDefault(),
                    x.Reason,
                }).ToListAsync(ct);
                return (total, data.Select(x => Row(("date", x.CreatedAt), ("action", ActionLabel(x.Action)),
                    ("serial", x.Serial is null ? null : admin ? CardSerial.Format(x.Serial) : CardSerial.Mask(x.Serial)),
                    ("company", x.Company), ("user", x.User), ("actor", admin ? x.Actor : null), ("reason", x.Reason))).ToList(), false);
            }
            case "transactions":
            {
                var tq = new TransactionListQuery { From = f.From, To = f.To, CompanyId = companyFilter, UserId = f.UserId, Search = f.Search };
                if (Enum.TryParse<TransactionType>(f.Type, true, out var type)) tq.Type = type;
                if (Enum.TryParse<TransactionStatus>(f.Status, true, out var status)) tq.Status = status;
                var q = transactions.Filter(transactions.Scoped(area), area, tq);
                if (area == CardArea.Company) q = q.Where(x => x.CompanyId == companyFilter);
                var total = await q.CountAsync(ct);
                var data = await transactions.Project(q.OrderByDescending(x => x.TransactionDate).Skip(skip).Take(take), area).ToListAsync(ct);
                return (total, data.Select(x => Row(("date", x.TransactionDate), ("reference", x.ReferenceNumber), ("card", x.CardSerialMasked), ("company", x.CompanyName),
                    ("user", x.UserFullName), ("type", TypeLabel(x.TransactionType)), ("status", x.Status.ToString()), ("amount", x.Amount), ("merchant", x.MerchantName),
                    ("source", x.IsSimulated ? "شبیه‌سازی" : x.Source))).ToList(), data.Any(x => x.IsSimulated));
            }
            case "members":
            {
                var q = db.CompanyMemberships.AsNoTracking().Where(m => m.CompanyId == companyFilter);
                if (f.Status is "active") q = q.Where(m => m.IsActive); else if (f.Status is "inactive") q = q.Where(m => !m.IsActive);
                if (search is not null) q = q.Where(m => m.User.FullName.Contains(search) || m.User.Mobile.Contains(search));
                var total = await q.CountAsync(ct);
                var data = await q.OrderBy(m => m.User.FullName).Skip(skip).Take(take).Select(m => new
                {
                    m.User.FullName, m.User.Mobile, m.EmployeeCode, Role = m.Role.Name,
                    Cards = db.Cards.Count(c => c.CompanyId == m.CompanyId && c.AssignedUserId == m.UserId), m.IsActive, m.StartDate,
                }).ToListAsync(ct);
                return (total, data.Select(x => Row(("name", x.FullName), ("mobile", x.Mobile), ("employeeCode", x.EmployeeCode), ("role", x.Role), ("cards", x.Cards),
                    ("status", x.IsActive ? "فعال" : "غیرفعال"), ("startDate", x.StartDate))).ToList(), false);
            }
            case "users":
            {
                var q = db.Users.AsNoTracking().AsQueryable();
                if (f.Status is "active") q = q.Where(x => x.IsActive); else if (f.Status is "inactive") q = q.Where(x => !x.IsActive);
                if (companyFilter is { } cf) q = q.Where(x => x.Memberships.Any(m => m.CompanyId == cf && m.IsActive));
                if (search is not null) q = q.Where(x => x.FullName.Contains(search) || x.Mobile.Contains(search));
                var total = await q.CountAsync(ct);
                var data = await q.OrderBy(x => x.FullName).Skip(skip).Take(take).Select(x => new
                {
                    x.FullName, x.Mobile, x.NationalCode, Memberships = x.Memberships.Count(m => m.IsActive),
                    Cards = db.Cards.Count(c => c.AssignedUserId == x.Id), x.IsActive, x.LastLoginAt, x.CreatedAt,
                }).ToListAsync(ct);
                return (total, data.Select(x => Row(("name", x.FullName), ("mobile", x.Mobile), ("nationalCode", x.NationalCode), ("memberships", x.Memberships), ("cards", x.Cards),
                    ("status", x.IsActive ? "فعال" : "غیرفعال"), ("lastLogin", x.LastLoginAt), ("createdAt", x.CreatedAt))).ToList(), false);
            }
            case "sms":
            {
                var q = db.SmsMessages.AsNoTracking().AsQueryable();
                if (companyFilter is { } cf) q = q.Where(x => x.CompanyId == cf);
                if (Enum.TryParse<SmsStatus>(f.Status, true, out var st)) q = q.Where(x => x.Status == st);
                if (from is { } a) q = q.Where(x => x.CreatedAt >= a);
                if (to is { } b) q = q.Where(x => x.CreatedAt < b);
                if (search is not null) q = q.Where(x => x.Mobile.Contains(search));
                var total = await q.CountAsync(ct);
                var data = await q.OrderByDescending(x => x.CreatedAt).Skip(skip).Take(take).ToListAsync(ct);
                return (total, data.Select(x => Row(("date", x.CreatedAt), ("mobile", x.Mobile), ("category", x.Category.ToString()), ("status", x.Status.ToString()),
                    ("provider", x.Provider), ("body", x.Body))).ToList(), false);
            }
            case "audit":
            {
                var q = db.AuditLogs.AsNoTracking().AsQueryable();
                if (companyFilter is { } cf) q = q.Where(x => x.CompanyId == cf);
                if (f.UserId is { } u) q = q.Where(x => x.ActorUserId == u);
                if (from is { } a) q = q.Where(x => x.CreatedAt >= a);
                if (to is { } b) q = q.Where(x => x.CreatedAt < b);
                if (search is not null) q = q.Where(x => x.Action.Contains(search));
                var total = await q.CountAsync(ct);
                var data = await Audit.AuditQueryService.Project(db, q.OrderByDescending(x => x.Id).Skip(skip).Take(take)).ToListAsync(ct);
                return (total, data.Select(x => Row(("date", x.CreatedAt), ("actor", x.ActorName), ("action", x.Action), ("entity", $"{x.EntityType}:{x.EntityId}"),
                    ("company", x.CompanyName), ("result", x.Result.ToString()), ("ip", x.IpAddress))).ToList(), false);
            }
            default:
                throw new NotFoundException("report", def.Code);
        }
    }

    private static IReadOnlyDictionary<string, object?> Row(params (string Key, object? Value)[] cells) => cells.ToDictionary(c => c.Key, c => c.Value);

    public static string TypeLabel(TransactionType t) => t switch
    {
        TransactionType.Purchase => "خرید", TransactionType.Refund => "استرداد", TransactionType.Charge => "شارژ", TransactionType.Adjustment => "اصلاحیه", _ => t.ToString(),
    };

    private static string ActionLabel(AssignmentAction a) => a switch
    {
        AssignmentAction.AssignedToCompany => "تخصیص به شرکت", AssignmentAction.AssignedToUser => "تخصیص به کاربر",
        AssignmentAction.UnassignedFromUser => "آزادسازی از کاربر", AssignmentAction.UnassignedFromCompany => "آزادسازی از شرکت", _ => a.ToString(),
    };
}
