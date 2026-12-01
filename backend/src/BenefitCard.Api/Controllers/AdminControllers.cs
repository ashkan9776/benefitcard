using BenefitCard.Api.Configuration;
using BenefitCard.Api.Filters;
using BenefitCard.Application.Features.Audit;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Companies;
using BenefitCard.Application.Features.Dashboards;
using BenefitCard.Application.Features.Imports;
using BenefitCard.Application.Features.Memberships;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Features.Reports;
using BenefitCard.Application.Features.Settings;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Features.Users;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Audit;
using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Companies;
using BenefitCard.Contracts.Dashboards;
using BenefitCard.Contracts.Memberships;
using BenefitCard.Contracts.Reports;
using BenefitCard.Contracts.Settings;
using BenefitCard.Contracts.Sms;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Contracts.Users;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Api.Controllers;

[Route("api/v1/admin/dashboard")]
public sealed class AdminDashboardController(DashboardService dashboards) : AdminControllerBase
{
    /// <summary>System-wide KPIs: companies, users, card status counts, transaction volume (flagged when simulated), 12-month card issuance and transaction trends (Jalali months), top companies and recent audit activity.</summary>
    [HttpGet, HasPermission(Permissions.DashboardRead)]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> Get(CancellationToken ct) => OkData(await dashboards.AdminAsync(ct));
}

[Route("api/v1/admin/companies")]
public sealed class AdminCompaniesController(CompanyService companies) : AdminControllerBase
{
    /// <summary>Paged list of companies. Filters: companyType, isActive, search (name, national id, mobile, owner). Sort keys: name, createdAt, nationalId, cardCount, memberCount, isActive.</summary>
    [HttpGet, HasPermission(Permissions.CompaniesRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<CompanyListItemDto>>>> List([FromQuery] CompanyListQuery q, CancellationToken ct) => OkData(await companies.ListAsync(q, ct));

    /// <summary>Company details with card and member counts. Returns rowVersion for optimistic concurrency.</summary>
    [HttpGet("{id:guid}"), HasPermission(Permissions.CompaniesRead)]
    public async Task<ActionResult<ApiResponse<CompanyDetailDto>>> Get(Guid id, CancellationToken ct) => OkData(await companies.GetAsync(id, ct));

    /// <summary>Creates a company and its owner membership in one transaction. The owner is matched by mobile (reused if active) or created. Individual: 10-digit national code; Legal: 11-digit national id + registration number.</summary>
    [HttpPost, HasPermission(Permissions.CompaniesCreate)]
    public async Task<ActionResult<ApiResponse<CompanyDetailDto>>> Create(CreateCompanyRequest req, CancellationToken ct)
    {
        var dto = await companies.CreateAsync(req, ct);
        return CreatedAtAction(nameof(Get), new { id = dto.Id }, new ApiResponse<CompanyDetailDto>(dto, HttpContext.TraceIdentifier));
    }

    /// <summary>Updates company data. Send the rowVersion from the last read; a stale value returns 409 CONCURRENCY_CONFLICT.</summary>
    [HttpPut("{id:guid}"), HasPermission(Permissions.CompaniesUpdate)]
    public async Task<ActionResult<ApiResponse<CompanyDetailDto>>> Update(Guid id, UpdateCompanyRequest req, CancellationToken ct) => OkData(await companies.UpdateAsync(id, req, ct));

    /// <summary>Activates or deactivates a company (never deleted). Members of an inactive company lose company-panel access immediately.</summary>
    [HttpPatch("{id:guid}/status"), HasPermission(Permissions.CompaniesUpdate)]
    public async Task<ActionResult<ApiResponse<CompanyDetailDto>>> SetStatus(Guid id, SetStatusRequest req, CancellationToken ct) => OkData(await companies.SetStatusAsync(id, req, ct));
}

[Route("api/v1/admin/companies/{companyId:guid}/members")]
public sealed class AdminMembersController(MembershipService memberships) : AdminControllerBase
{
    /// <summary>Paged members of a company. Filters: isActive, roleCode, search (name, mobile, employee code, national code).</summary>
    [HttpGet, HasPermission(Permissions.CompaniesRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<MembershipDto>>>> List(Guid companyId, [FromQuery] MemberListQuery q, CancellationToken ct) => OkData(await memberships.ListAsync(companyId, q, ct));

    /// <summary>One membership of the company.</summary>
    [HttpGet("{memberId:guid}"), HasPermission(Permissions.CompaniesRead)]
    public async Task<ActionResult<ApiResponse<MembershipDto>>> Get(Guid companyId, Guid memberId, CancellationToken ct) => OkData(await memberships.GetAsync(companyId, memberId, ct));

    /// <summary>Adds a member: an existing user (userId) or find-or-create by mobile + fullName. Only company roles and company-scope extra permissions are accepted. One active membership per user and company.</summary>
    [HttpPost, HasPermission(Permissions.MembershipsManage)]
    public async Task<ActionResult<ApiResponse<MembershipDto>>> Add(Guid companyId, AddMemberRequest req, CancellationToken ct) => OkData(await memberships.AddAsync(companyId, req, ct));

    /// <summary>Changes role, employee code, job title, end date and extra company permissions. Requires rowVersion.</summary>
    [HttpPut("{memberId:guid}"), HasPermission(Permissions.MembershipsManage)]
    public async Task<ActionResult<ApiResponse<MembershipDto>>> Update(Guid companyId, Guid memberId, UpdateMemberRequest req, CancellationToken ct) => OkData(await memberships.UpdateAsync(companyId, memberId, req, ct));

    /// <summary>Activates or deactivates a membership (deactivation sets the end date).</summary>
    [HttpPatch("{memberId:guid}/status"), HasPermission(Permissions.MembershipsManage)]
    public async Task<ActionResult<ApiResponse<MembershipDto>>> SetStatus(Guid companyId, Guid memberId, SetStatusRequest req, CancellationToken ct) => OkData(await memberships.SetStatusAsync(companyId, memberId, req, ct));
}

[Route("api/v1/admin/users")]
public sealed class AdminUsersController(UserService users, UserImportService imports) : AdminControllerBase
{
    /// <summary>Paged users. Filters: isActive, companyId (active member of), isSystemAdmin, search (name, mobile, national code).</summary>
    [HttpGet, HasPermission(Permissions.UsersRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<UserListItemDto>>>> List([FromQuery] UserListQuery q, CancellationToken ct) => OkData(await users.ListAsync(q, ct));

    /// <summary>User details with system roles, memberships and assigned cards (full serials).</summary>
    [HttpGet("{id:guid}"), HasPermission(Permissions.UsersRead)]
    public async Task<ActionResult<ApiResponse<UserDetailDto>>> Get(Guid id, CancellationToken ct) => OkData(await users.GetAsync(id, ct));

    /// <summary>Audit entries performed by or about the user.</summary>
    [HttpGet("{id:guid}/activity"), HasPermission(Permissions.AuditRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<AuditLogDto>>>> Activity(Guid id, [FromQuery] PageQuery q, CancellationToken ct) => OkData(await users.ActivityAsync(id, q, ct));

    /// <summary>Creates a user. Mobile is normalized to 09xxxxxxxxx and must be unique.</summary>
    [HttpPost, HasPermission(Permissions.UsersCreate)]
    public async Task<ActionResult<ApiResponse<UserDetailDto>>> Create(CreateUserRequest req, CancellationToken ct) => OkData(await users.CreateAsync(req, ct));

    /// <summary>Updates a user. Changing the mobile (login identifier) revokes all of the user's sessions. Requires rowVersion.</summary>
    [HttpPut("{id:guid}"), HasPermission(Permissions.UsersUpdate)]
    public async Task<ActionResult<ApiResponse<UserDetailDto>>> Update(Guid id, UpdateUserRequest req, CancellationToken ct) => OkData(await users.UpdateAsync(id, req, ct));

    /// <summary>Activates or deactivates a user. Deactivation revokes all sessions immediately. You cannot deactivate yourself.</summary>
    [HttpPatch("{id:guid}/status"), HasPermission(Permissions.UsersUpdate)]
    public async Task<ActionResult<ApiResponse<UserDetailDto>>> SetStatus(Guid id, SetStatusRequest req, CancellationToken ct) => OkData(await users.SetStatusAsync(id, req, ct));

    /// <summary>Replaces the user's system roles (e.g. SYSTEM_ADMIN). Self-demotion and removing the last active admin are rejected.</summary>
    [HttpPut("{id:guid}/system-roles"), HasPermission(Permissions.RolesAssign)]
    public async Task<ActionResult<ApiResponse<UserDetailDto>>> SetSystemRoles(Guid id, SetSystemRolesRequest req, CancellationToken ct) => OkData(await users.SetSystemRolesAsync(id, req, ct));

    // ---------------- Excel import ----------------

    /// <summary>Downloads the Excel template for user import (columns: موبایل, نام و نام خانوادگی, کد ملی, کد پرسنلی).</summary>
    [HttpGet("import-template"), HasPermission(Permissions.UsersImport), ProducesFile("xlsx")]
    public IActionResult ImportTemplate() => File(imports.Template(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "users-import-template.xlsx");

    /// <summary>Upload + validate (dry run). Nothing is created until the job is confirmed.</summary>
    [HttpPost("import"), HasPermission(Permissions.UsersImport), RequestSizeLimit(UserImportService.MaxFileBytes + 64 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ApiResponse<ImportJobDto>>> Import(IFormFile file, [FromForm] Guid? companyId, [FromForm] string? roleCode, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return OkData(await imports.UploadAsync(stream, file.FileName, file.Length, companyId, roleCode, ct));
    }

    /// <summary>Paged history of import jobs.</summary>
    [HttpGet("import"), HasPermission(Permissions.UsersImport)]
    public async Task<ActionResult<ApiResponse<PagedResult<ImportJobDto>>>> ImportHistory([FromQuery] PageQuery q, CancellationToken ct) => OkData(await imports.HistoryAsync(q, ct));

    /// <summary>Import job status with a preview of up to 200 rows (problem rows first).</summary>
    [HttpGet("import/{jobId:guid}"), HasPermission(Permissions.UsersImport)]
    public async Task<ActionResult<ApiResponse<ImportJobDto>>> ImportJob(Guid jobId, CancellationToken ct) => OkData(await imports.GetAsync(jobId, ct));

    /// <summary>Import result: totals and row-level errors ({ row, reason }).</summary>
    [HttpGet("import/{jobId:guid}/summary"), HasPermission(Permissions.UsersImport)]
    public async Task<ActionResult<ApiResponse<ImportResultSummary>>> ImportSummary(Guid jobId, CancellationToken ct) => OkData(await imports.SummaryAsync(jobId, ct));

    /// <summary>Queues the validated import for background processing. Idempotent; a failed job can be retried (already imported rows are skipped).</summary>
    [HttpPost("import/{jobId:guid}/confirm"), HasPermission(Permissions.UsersImport)]
    public async Task<ActionResult<ApiResponse<ImportJobDto>>> ConfirmImport(Guid jobId, CancellationToken ct) => OkData(await imports.ConfirmAsync(jobId, ct));

    /// <summary>Cancels a validated (not yet confirmed) import.</summary>
    [HttpPost("import/{jobId:guid}/cancel"), HasPermission(Permissions.UsersImport)]
    public async Task<ActionResult<ApiResponse<ImportJobDto>>> CancelImport(Guid jobId, CancellationToken ct) => OkData(await imports.CancelAsync(jobId, ct));

    /// <summary>Downloads the rows that were invalid, skipped or failed, with reasons, as Excel.</summary>
    [HttpGet("import/{jobId:guid}/errors"), HasPermission(Permissions.UsersImport), ProducesFile("xlsx")]
    public async Task<IActionResult> ImportErrors(Guid jobId, CancellationToken ct) => FileResult(await imports.ErrorReportAsync(jobId, ct));
}

[Route("api/v1/admin/cards")]
public sealed class AdminCardsController(CardService cards, CardQueries queries, TransactionQueries transactions) : AdminControllerBase
{
    /// <summary>Paged cards (full serials). Filters: status, companyId, userId, assigned, expiresFrom/expiresTo, batchId, search (serial, holder, mobile, company, label).</summary>
    [HttpGet, HasPermission(Permissions.CardsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<CardListItemDto>>>> List([FromQuery] CardListQuery q, CancellationToken ct) => OkData(await queries.ListAsync(CardArea.Admin, q, ct));

    /// <summary>Card details: status, allowed next statuses, holder, balance (null = unknown), assignment history, rowVersion.</summary>
    [HttpGet("{id:guid}"), HasPermission(Permissions.CardsRead)]
    public async Task<ActionResult<ApiResponse<CardDetailDto>>> Get(Guid id, CancellationToken ct) => OkData(await queries.GetAsync(CardArea.Admin, id, ct));

    /// <summary>Issues one card with a random 16-digit internal serial (Luhn check digit). Optional company and expiration (default from settings).</summary>
    [HttpPost, HasPermission(Permissions.CardsCreate)]
    public async Task<ActionResult<ApiResponse<CardDetailDto>>> Create(CreateCardRequest req, CancellationToken ct) => OkData(await cards.CreateAsync(req, ct));

    /// <summary>Generates N unique random serials atomically. Idempotent on IdempotencyKey.</summary>
    [HttpPost("bulk-create"), HasPermission(Permissions.CardsCreate)]
    public async Task<ActionResult<ApiResponse<BulkCreateCardsResult>>> BulkCreate(BulkCreateCardsRequest req, CancellationToken ct) => OkData(await cards.BulkCreateAsync(req, ct));

    /// <summary>Paged list of card generation batches.</summary>
    [HttpGet("batches"), HasPermission(Permissions.CardsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<CardBatchDto>>>> Batches([FromQuery] PageQuery q, CancellationToken ct) => OkData(await cards.BatchesAsync(q, ct));

    /// <summary>Downloads the serials of a batch. format = xlsx (default) or pdf.</summary>
    [HttpGet("batches/{batchId:guid}/export"), HasPermission(Permissions.ReportsExport), ProducesFile("xlsx", "pdf")]
    public async Task<IActionResult> ExportBatch(Guid batchId, [FromQuery] string format = "xlsx", CancellationToken ct = default) => FileResult(await cards.ExportBatchAsync(batchId, format, ct));

    /// <summary>Assigns cards to a company and optionally to an active member. All-or-nothing: if any card is not assignable nothing changes and 409 lists the failing cards.</summary>
    [HttpPost("assign"), HasPermission(Permissions.CardsAssign)]
    public async Task<ActionResult<ApiResponse<BulkCardOperationResult>>> Assign(AssignCardsRequest req, CancellationToken ct) => OkData(await cards.AssignAsync(req, ct));

    /// <summary>Removes the holder (scope=user) or also releases the company (scope=company). Only Created/Suspended cards. All-or-nothing.</summary>
    [HttpPost("unassign"), HasPermission(Permissions.CardsAssign)]
    public async Task<ActionResult<ApiResponse<BulkCardOperationResult>>> Unassign(UnassignCardsRequest req, CancellationToken ct) => OkData(await cards.UnassignAsync(req, ct));

    /// <summary>Changes card status following the lifecycle rules (Created→Active/Cancelled, Active↔Suspended, →Expired/Cancelled). Activation requires a holder who is an effective member. Reason required for Suspended/Cancelled.</summary>
    [HttpPatch("{id:guid}/status"), HasPermission(Permissions.CardsStatusUpdate)]
    public async Task<ActionResult<ApiResponse<CardDetailDto>>> SetStatus(Guid id, ChangeCardStatusRequest req, CancellationToken ct) => OkData(await cards.ChangeStatusAsync(id, req, ct));

    /// <summary>Queues an SMS to the card holder using a template (default CARD_INFO).</summary>
    [HttpPost("{id:guid}/send-sms"), HasPermission(Permissions.SmsSend)]
    public async Task<ActionResult<ApiResponse<QueuedSmsResult>>> SendSms(Guid id, SendCardSmsRequest req, CancellationToken ct) => OkData(new QueuedSmsResult(await cards.SendCardSmsAsync(id, req, ct)));

    /// <summary>Paged transactions of one card.</summary>
    [HttpGet("{id:guid}/transactions"), HasPermission(Permissions.TransactionsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<TransactionDto>>>> Transactions(Guid id, [FromQuery] TransactionListQuery q, CancellationToken ct)
    {
        q.CardId = id;
        return OkData(await transactions.ListAsync(CardArea.Admin, q, ct));
    }
}

[Route("api/v1/admin/transactions")]
public sealed class AdminTransactionsController(TransactionQueries transactions) : AdminControllerBase
{
    /// <summary>Paged transactions across all companies. Filters: from/to (dates), companyId, userId, cardId, type, status, minAmount/maxAmount, search (reference, merchant).</summary>
    [HttpGet, HasPermission(Permissions.TransactionsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<TransactionDto>>>> List([FromQuery] TransactionListQuery q, CancellationToken ct) => OkData(await transactions.ListAsync(CardArea.Admin, q, ct));

    /// <summary>One transaction. Transactions are immutable.</summary>
    [HttpGet("{id:guid}"), HasPermission(Permissions.TransactionsRead)]
    public async Task<ActionResult<ApiResponse<TransactionDto>>> Get(Guid id, CancellationToken ct) => OkData(await transactions.GetAsync(CardArea.Admin, id, ct));
}

[Route("api/v1/admin/reports")]
public sealed class AdminReportsController(ReportService reports) : AdminControllerBase
{
    /// <summary>Available admin reports and the filters each accepts.</summary>
    [HttpGet, HasPermission(Permissions.ReportsRead)]
    public ActionResult<ApiResponse<IReadOnlyList<ReportDefinitionDto>>> Definitions() => OkData(reports.Definitions(CardArea.Admin));

    /// <summary>Runs a report and returns one page of rows (preview). code: summary, companies, cards, assignments, transactions, balances, expired-cards, suspended-cards, users, sms, audit.</summary>
    [HttpGet("{code}"), HasPermission(Permissions.ReportsRead)]
    public async Task<ActionResult<ApiResponse<ReportResultDto>>> Run(string code, [FromQuery] ReportQuery q, CancellationToken ct) => OkData(await reports.RunAsync(CardArea.Admin, code, q, ct));

    /// <summary>Exports a report as xlsx or pdf (RTL, Jalali dates, max 50,000 rows). Audited.</summary>
    [HttpPost("export"), HasPermission(Permissions.ReportsExport), ProducesFile("xlsx", "pdf")]
    public async Task<IActionResult> Export(ExportReportRequest req, CancellationToken ct) => FileResult(await reports.ExportAsync(CardArea.Admin, req, ct));
}

[Route("api/v1/admin/sms")]
public sealed class AdminSmsController(SmsService sms) : AdminControllerBase
{
    /// <summary>Paged SMS history. Filters: status, category, batchId, companyId, from/to, search (mobile, text).</summary>
    [HttpGet("messages"), HasPermission(Permissions.SmsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<SmsMessageDto>>>> Messages([FromQuery] SmsListQuery q, CancellationToken ct) => OkData(await sms.ListAsync(q, ct));

    /// <summary>Sends one SMS to a user (userId) or a mobile, from a template or free text. Sent synchronously through the configured provider.</summary>
    [HttpPost("send"), HasPermission(Permissions.SmsSend)]
    public async Task<ActionResult<ApiResponse<SmsMessageDto>>> Send(SendSmsRequest req, CancellationToken ct) => OkData(await sms.SendSingleAsync(req, ct));

    /// <summary>Queues an SMS to many recipients: users (userIds), company (all active members), or mobiles. Max 20,000. Dispatched in the background.</summary>
    [HttpPost("bulk"), HasPermission(Permissions.SmsSend)]
    public async Task<ActionResult<ApiResponse<BulkSmsResult>>> Bulk(BulkSmsRequest req, CancellationToken ct) => OkData(await sms.SendBulkAsync(req, ct));

    /// <summary>Renders a template or text (with a user's name if given) and returns length and SMS segment count.</summary>
    [HttpPost("preview"), HasPermission(Permissions.SmsSend)]
    public async Task<ActionResult<ApiResponse<SmsPreviewDto>>> Preview(SmsPreviewRequest req, CancellationToken ct) => OkData(await sms.PreviewAsync(req, ct));

    /// <summary>All SMS templates. Placeholders: {name} {company} {card} {expiry} {status} {signature}.</summary>
    [HttpGet("templates"), HasPermission(Permissions.SmsRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SmsTemplateDto>>>> Templates(CancellationToken ct) => OkData(await sms.TemplatesAsync(ct));

    /// <summary>Creates an SMS template.</summary>
    [HttpPost("templates"), HasPermission(Permissions.SettingsManage)]
    public async Task<ActionResult<ApiResponse<SmsTemplateDto>>> CreateTemplate(UpsertSmsTemplateRequest req, CancellationToken ct) => OkData(await sms.UpsertTemplateAsync(null, req, ct));

    /// <summary>Updates an SMS template (system template codes cannot change).</summary>
    [HttpPut("templates/{id:guid}"), HasPermission(Permissions.SettingsManage)]
    public async Task<ActionResult<ApiResponse<SmsTemplateDto>>> UpdateTemplate(Guid id, UpsertSmsTemplateRequest req, CancellationToken ct) => OkData(await sms.UpsertTemplateAsync(id, req, ct));
}

[Route("api/v1/admin/audit-logs")]
public sealed class AdminAuditController(AuditQueryService audit) : AdminControllerBase
{
    /// <summary>Paged audit log. Filters: from/to, actorUserId, action (prefix), entityType, entityId, companyId, result, search.</summary>
    [HttpGet, HasPermission(Permissions.AuditRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<AuditLogDto>>>> List([FromQuery] AuditListQuery q, CancellationToken ct) => OkData(await audit.ListAsync(q, ct));

    /// <summary>One audit entry with old/new values.</summary>
    [HttpGet("{id:long}"), HasPermission(Permissions.AuditRead)]
    public async Task<ActionResult<ApiResponse<AuditLogDto>>> Get(long id, CancellationToken ct) => OkData(await audit.GetAsync(id, ct));

    /// <summary>Distinct audit action names (for filter drop-downs).</summary>
    [HttpGet("actions"), HasPermission(Permissions.AuditRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<string>>>> Actions(CancellationToken ct) => OkData(await audit.ActionsAsync(ct));
}

[Route("api/v1/admin/settings")]
public sealed class AdminSettingsController(SettingsService settings) : AdminControllerBase
{
    /// <summary>Business settings with current values (secrets are never exposed here).</summary>
    [HttpGet, HasPermission(Permissions.SettingsManage)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SettingDto>>>> List(CancellationToken ct) => OkData(await settings.ListAsync(ct));

    /// <summary>Updates whitelisted settings; unknown keys or invalid values return 400.</summary>
    [HttpPut, HasPermission(Permissions.SettingsManage)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SettingDto>>>> Update(UpdateSettingsRequest req, CancellationToken ct) => OkData(await settings.UpdateAsync(req, ct));
}

[Route("api/v1/admin/lookups")]
public sealed class AdminLookupsController(CompanyService companies, UserService users, IAppDbContext db) : AdminControllerBase
{
    /// <summary>Up to 20 active companies matching search; or exactly one by id (also inactive) to label a pre-selected value.</summary>
    [HttpGet("companies"), HasPermission(Permissions.CompaniesRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItem>>>> Companies([FromQuery] string? search, [FromQuery] Guid? id, CancellationToken ct) => OkData(await companies.LookupAsync(search, ct, id));

    /// <summary>Up to 20 active users matching search (optionally members of companyId); or exactly one by id.</summary>
    [HttpGet("users"), HasPermission(Permissions.UsersRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LookupItem>>>> Users([FromQuery] string? search, [FromQuery] Guid? companyId, [FromQuery] Guid? id, CancellationToken ct) => OkData(await users.LookupAsync(search, companyId, ct, id));

    /// <summary>Roles with scope and permission codes.</summary>
    [HttpGet("roles"), HasPermission(Permissions.UsersRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RoleDto>>>> Roles(CancellationToken ct) =>
        OkData<IReadOnlyList<RoleDto>>(await db.Roles.AsNoTracking().OrderBy(r => r.Id)
            .Select(r => new RoleDto(r.Code, r.Name, r.Description, r.Scope, r.Permissions.Select(p => p.Permission.Code).ToList())).ToListAsync(ct));

    /// <summary>Permission catalogue, optionally filtered by scope (System | Company).</summary>
    [HttpGet("permissions"), HasPermission(Permissions.UsersRead)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PermissionDto>>>> PermissionList([FromQuery] RoleScope? scope, CancellationToken ct) =>
        OkData<IReadOnlyList<PermissionDto>>(await db.Permissions.AsNoTracking().Where(p => scope == null || p.Scope == scope).OrderBy(p => p.Code)
            .Select(p => new PermissionDto(p.Code, p.Description, p.Scope)).ToListAsync(ct));
}
