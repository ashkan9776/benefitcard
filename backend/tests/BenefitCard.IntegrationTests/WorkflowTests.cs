using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using BenefitCard.Domain.Enums;
using BenefitCard.Infrastructure.Sms;
using BenefitCard.Tests.Shared;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthenticationFlowTests(TestApp app)
{
    [Fact]
    public async Task Otp_login_me_and_context_selection()
    {
        var a = await app.CreateCompanyAsync();
        var c = await app.LoginAsync(a.OwnerMobile);
        var me = await c.GetDataAsync("/api/v1/auth/me");
        Assert.Equal(a.CompanyId, me.GetProperty("currentCompany").GetProperty("companyId").GetGuid()); // single company → auto-selected
        Assert.Contains("company.cards.read", me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));
        Assert.DoesNotContain("cards.create", me.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()));

        var cleared = await c.DataAsync(await c.PostAsync("/api/v1/auth/select-context", new { companyId = (Guid?)null }));
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("currentCompany").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/v1/company/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Persian_digits_and_international_format_log_in()
    {
        var a = await app.CreateCompanyAsync();
        var persian = string.Concat(a.EmployeeMobile.Select(ch => (char)('۰' + (ch - '0'))));
        var c = app.Client();
        (await c.PostAsync("/api/v1/auth/request-otp", new { mobile = persian })).EnsureSuccessStatusCode();
        var code = TestApp.OtpFor(a.EmployeeMobile)!;
        var res = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = "+98" + a.EmployeeMobile[1..], code });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Validation_errors_use_standard_envelope()
    {
        var res = await app.Client().PostAsync("/api/v1/auth/request-otp", new { mobile = "123" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var root = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("VALIDATION_ERROR", root.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal("mobile", root.GetProperty("error").GetProperty("details")[0].GetProperty("field").GetString());
        Assert.False(string.IsNullOrEmpty(root.GetProperty("requestId").GetString()));
    }
}

[Collection(ApiCollection.Name)]
public class CompanyAndUserTests(TestApp app)
{
    [Fact]
    public async Task Create_company_creates_owner_and_membership_then_owner_can_log_in()
    {
        var admin = await app.AdminAsync();
        var ownerMobile = TestApp.NewMobile();
        var nid = TestApp.LegalId($"20{Random.Shared.Next(10_000_000, 99_999_999)}");
        var res = await admin.PostAsync("/api/v1/admin/companies", new
        {
            companyType = "Legal", name = "شرکت آزمون ایجاد", nationalId = nid, registrationNumber = "998877", mobile = ownerMobile, address = "تهران",
            owner = new { mobile = ownerMobile, fullName = "مدیر جدید", nationalCode = (string?)null },
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var company = await admin.DataAsync(res);
        Assert.Equal("مدیر جدید", company.GetProperty("ownerName").GetString());

        var dup = await admin.PostAsync("/api/v1/admin/companies", new
        {
            companyType = "Legal", name = "تکراری", nationalId = nid, registrationNumber = "1", mobile = ownerMobile,
            owner = new { mobile = ownerMobile, fullName = "مدیر جدید" },
        });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var owner = await app.LoginAsync(ownerMobile);
        var dash = await owner.GetDataAsync("/api/v1/company/dashboard");
        Assert.Equal(company.Id(), dash.GetProperty("companyId").GetGuid());
    }

    [Fact]
    public async Task Update_requires_current_row_version()
    {
        var a = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var c = await admin.GetDataAsync($"/api/v1/admin/companies/{a.CompanyId}");
        var body = new
        {
            companyType = "Legal", name = "نام جدید", nationalId = c.GetProperty("nationalId").GetString(), registrationNumber = "1234",
            mobile = c.GetProperty("mobile").GetString(), address = "آدرس", rowVersion = c.GetProperty("rowVersion").GetString(),
        };
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsync($"/api/v1/admin/companies/{a.CompanyId}", body)).StatusCode);
        var stale = await admin.PutAsync($"/api/v1/admin/companies/{a.CompanyId}", body with { });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("CONCURRENCY_CONFLICT", await ApiClient.ErrorCodeAsync(stale));
    }

    [Fact]
    public async Task Users_crud_and_duplicate_mobile()
    {
        var admin = await app.AdminAsync();
        var mobile = TestApp.NewMobile();
        var created = await admin.DataAsync(await admin.PostAsync("/api/v1/admin/users", new { mobile, fullName = "کاربر تازه" }));
        Assert.Equal(mobile, created.GetProperty("mobile").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/v1/admin/users", new { mobile = "+98" + mobile[1..], fullName = "تکراری" })).StatusCode);

        var list = await admin.GetDataAsync($"/api/v1/admin/users?search={mobile}");
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());

        var self = await admin.GetDataAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PatchAsync($"/api/v1/admin/users/{self.Id()}/status", new { isActive = false })).StatusCode);
    }

    [Fact]
    public async Task Lookups_resolve_a_single_item_by_id_even_if_inactive()
    {
        var a = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        (await admin.PatchAsync($"/api/v1/admin/companies/{a.CompanyId}/status", new { isActive = false })).EnsureSuccessStatusCode();
        var byId = await admin.GetDataAsync($"/api/v1/admin/lookups/companies?id={a.CompanyId}");
        Assert.Equal(a.CompanyId.ToString(), byId[0].GetProperty("id").GetString());
        var user = await admin.GetDataAsync($"/api/v1/admin/lookups/users?id={a.EmployeeId}");
        Assert.Equal(1, user.GetArrayLength());
    }

    [Fact]
    public async Task Memberships_prevent_duplicates_and_support_multiple_companies()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var add = await admin.PostAsync($"/api/v1/admin/companies/{b.CompanyId}/members", new { userId = a.EmployeeId, roleCode = "COMPANY_MANAGER" });
        add.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/v1/admin/companies/{b.CompanyId}/members", new { userId = a.EmployeeId, roleCode = "EMPLOYEE" })).StatusCode);

        // Employee in A, manager in B → can select B only.
        var c = await app.LoginAsync(a.EmployeeMobile);
        var me = await c.GetDataAsync("/api/v1/auth/me");
        Assert.Equal([b.CompanyId], me.GetProperty("availableCompanies").EnumerateArray().Select(x => x.GetProperty("companyId").GetGuid()).ToList());
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync("/api/v1/auth/select-context", new { companyId = b.CompanyId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/v1/company/dashboard")).StatusCode);
    }
}

[Collection(ApiCollection.Name)]
public class CardWorkflowTests(TestApp app)
{
    [Fact]
    public async Task Bulk_create_is_idempotent_and_detects_key_reuse()
    {
        var admin = await app.AdminAsync();
        var key = Guid.NewGuid().ToString();
        var first = await admin.DataAsync(await admin.PostAsync("/api/v1/admin/cards/bulk-create", new { quantity = 25, idempotencyKey = key }));
        Assert.Equal(25, first.GetProperty("cards").GetArrayLength());
        var serials = first.GetProperty("cards").EnumerateArray().Select(c => c.GetProperty("serial").GetString()).ToList();
        Assert.Equal(25, serials.Distinct().Count());

        var again = await admin.DataAsync(await admin.PostAsync("/api/v1/admin/cards/bulk-create", new { quantity = 25, idempotencyKey = key }));
        Assert.True(again.GetProperty("replayed").GetBoolean());
        Assert.Equal(first.GetProperty("batchId").GetGuid(), again.GetProperty("batchId").GetGuid());

        var conflict = await admin.PostAsync("/api/v1/admin/cards/bulk-create", new { quantity = 3, idempotencyKey = key });
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", await ApiClient.ErrorCodeAsync(conflict));

        var batch = await admin.Http.GetAsync($"/api/v1/admin/cards/batches/{first.GetProperty("batchId").GetGuid()}/export?format=pdf");
        Assert.Equal("application/pdf", batch.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await batch.Content.ReadAsByteArrayAsync())[..4]));
    }

    [Fact]
    public async Task Assign_activate_suspend_unassign_with_history_audit_and_sms()
    {
        var a = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var created = await admin.DataAsync(await admin.PostAsync("/api/v1/admin/cards", new { label = "کارت آزمون" }));
        var id = created.Id();
        Assert.Equal("Created", created.GetProperty("status").GetString());

        (await admin.PostAsync("/api/v1/admin/cards/assign", new { cardIds = new[] { id }, companyId = a.CompanyId, userId = a.EmployeeId, reason = "آزمون" })).EnsureSuccessStatusCode();
        var assignedSms = MockSmsProvider.LastFor(a.EmployeeMobile);
        Assert.NotNull(assignedSms);
        Assert.Contains("تخصیص", assignedSms!.Text);

        var active = await admin.DataAsync(await admin.PatchAsync($"/api/v1/admin/cards/{id}/status", new { status = "Active" }));
        Assert.Equal("Active", active.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync("/api/v1/admin/cards/unassign", new { cardIds = new[] { id }, scope = "user" })).StatusCode);

        (await admin.PatchAsync($"/api/v1/admin/cards/{id}/status", new { status = "Suspended", reason = "گم شده" })).EnsureSuccessStatusCode();
        (await admin.PostAsync("/api/v1/admin/cards/unassign", new { cardIds = new[] { id }, scope = "user", reason = "تعویض" })).EnsureSuccessStatusCode();

        var detail = await admin.GetDataAsync($"/api/v1/admin/cards/{id}");
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("assignedUserId").ValueKind);
        var actions = detail.GetProperty("assignmentHistory").EnumerateArray().Select(h => h.GetProperty("action").GetString()).ToList();
        Assert.Contains("AssignedToUser", actions);
        Assert.Contains("UnassignedFromUser", actions);

        var audit = await app.DbAsync(db => db.AuditLogs.Where(l => l.EntityId == id.ToString()).Select(l => l.Action).ToListAsync());
        Assert.Contains("card.assigned", audit);
        Assert.Contains("card.status.changed", audit);
        Assert.Contains("card.unassigned", audit);
    }

    [Fact]
    public async Task Company_and_personal_views_mask_serials()
    {
        var a = await app.CreateCompanyAsync();
        var owner = await app.LoginAsync(a.OwnerMobile);
        var card = await owner.GetDataAsync($"/api/v1/company/cards/{a.EmployeeCardId}");
        Assert.Equal(JsonValueKind.Null, card.GetProperty("serial").ValueKind);
        Assert.Contains("••••", card.GetProperty("serialMasked").GetString());

        var emp = await app.LoginAsync(a.EmployeeMobile);
        var mine = await emp.GetDataAsync($"/api/v1/me/cards/{a.EmployeeCardId}");
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("serial").ValueKind);
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("holderMobile").ValueKind);
    }
}

[Collection(ApiCollection.Name)]
public class ImportTests(TestApp app)
{
    private static byte[] Workbook(params (string Mobile, string Name, string? Nid)[] rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("کاربران");
        ws.Cell(1, 1).Value = "موبایل"; ws.Cell(1, 2).Value = "نام و نام خانوادگی"; ws.Cell(1, 3).Value = "کد ملی";
        for (var i = 0; i < rows.Length; i++)
        {
            ws.Cell(i + 2, 1).Value = rows[i].Mobile; ws.Cell(i + 2, 2).Value = rows[i].Name; ws.Cell(i + 2, 3).Value = rows[i].Nid ?? "";
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    [Fact]
    public async Task Upload_preview_confirm_creates_users_and_memberships()
    {
        var a = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var m1 = TestApp.NewMobile(); var m2 = TestApp.NewMobile();
        var file = Workbook((m1, "وارد شده یک", null), (m2[1..], "وارد شده دو", TestApp.NationalCode("123456789")), ("0912", "شماره بد", null), (m1, "تکراری", null), (a.EmployeeMobile, "عضو فعلی", null));

        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", "users.xlsx");
        form.Add(new StringContent(a.CompanyId.ToString()), "companyId");
        var job = await admin.DataAsync(await admin.Http.PostAsync("/api/v1/admin/users/import", form));

        Assert.Equal("Validated", job.GetProperty("status").GetString());
        Assert.Equal(5, job.GetProperty("totalRows").GetInt32());
        Assert.Equal(2, job.GetProperty("validRows").GetInt32());
        Assert.Equal(2, job.GetProperty("invalidRows").GetInt32());
        Assert.Equal(1, job.GetProperty("skippedCount").GetInt32());
        Assert.False(await app.DbAsync(db => db.Users.AnyAsync(u => u.Mobile == m1))); // dry run created nothing

        var jobId = job.Id();
        var done = await admin.DataAsync(await admin.PostAsync($"/api/v1/admin/users/import/{jobId}/confirm", null));
        var final = await admin.GetDataAsync($"/api/v1/admin/users/import/{jobId}");
        Assert.Equal("Completed", final.GetProperty("status").GetString());
        Assert.Equal(2, final.GetProperty("successCount").GetInt32());
        Assert.True(await app.DbAsync(db => db.CompanyMemberships.AnyAsync(m => m.CompanyId == a.CompanyId && m.User.Mobile == m2)));

        var summary = await admin.GetDataAsync($"/api/v1/admin/users/import/{jobId}/summary");
        Assert.Equal(2, summary.GetProperty("errors").GetArrayLength());
        Assert.Equal(4, summary.GetProperty("errors")[0].GetProperty("row").GetInt32());

        // Re-confirming is a no-op.
        (await admin.PostAsync($"/api/v1/admin/users/import/{jobId}/confirm", null)).EnsureSuccessStatusCode();
        Assert.Equal(1, await app.DbAsync(db => db.Users.CountAsync(u => u.Mobile == m1)));
    }

    [Fact]
    public async Task Rejects_non_excel_upload()
    {
        var admin = await app.AdminAsync();
        using var form = new MultipartFormDataContent { { new ByteArrayContent("not,a,zip"u8.ToArray()), "file", "users.xlsx" } };
        var res = await admin.Http.PostAsync("/api/v1/admin/users/import", form);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Template_downloads()
    {
        var admin = await app.AdminAsync();
        var res = await admin.GetAsync("/api/v1/admin/users/import-template");
        using var wb = new XLWorkbook(await res.Content.ReadAsStreamAsync());
        Assert.Equal("موبایل", wb.Worksheet(1).Cell(1, 1).GetString());
    }
}

[Collection(ApiCollection.Name)]
public class ReportingAndDashboardTests(TestApp app)
{
    [Fact]
    public async Task Admin_report_definitions_run_and_export()
    {
        var admin = await app.AdminAsync();
        await app.CreateCompanyAsync();
        var defs = await admin.GetDataAsync("/api/v1/admin/reports");
        foreach (var code in defs.EnumerateArray().Select(d => d.GetProperty("code").GetString()))
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/admin/reports/{code}?pageSize=5")).StatusCode);

        var xlsx = await admin.PostAsync("/api/v1/admin/reports/export", new { reportCode = "transactions", format = "xlsx" });
        using var wb = new XLWorkbook(await xlsx.Content.ReadAsStreamAsync());
        Assert.True(wb.Worksheet(1).RightToLeft);
        var pdf = await admin.PostAsync("/api/v1/admin/reports/export", new { reportCode = "cards", format = "pdf" });
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));
        Assert.True(await app.DbAsync(db => db.AuditLogs.AnyAsync(l => l.Action == "report.exported")));
    }

    [Fact]
    public async Task Dashboards_respect_scope_and_flag_simulated_data()
    {
        var a = await app.CreateCompanyAsync();
        var owner = await app.LoginAsync(a.OwnerMobile);
        var dash = await owner.GetDataAsync("/api/v1/company/dashboard");
        Assert.Equal(3, dash.GetProperty("cards").GetProperty("total").GetInt32());
        Assert.True(dash.GetProperty("transactionsThisMonth").GetProperty("includesSimulated").GetBoolean());

        var emp = await app.LoginAsync(a.EmployeeMobile);
        var me = await emp.GetDataAsync("/api/v1/me/dashboard");
        Assert.Single(me.GetProperty("cards").EnumerateArray());
        Assert.Equal(150_000m, me.GetProperty("summary").GetProperty("spentThisMonth").GetDecimal());
        // No balance source configured → unknown, never zero-filled.
        Assert.Equal(0, me.GetProperty("summary").GetProperty("balance").GetProperty("knownCount").GetInt32());

        var admin = await app.AdminAsync();
        var adm = await admin.GetDataAsync("/api/v1/admin/dashboard");
        Assert.Equal(12, adm.GetProperty("cardIssuance").GetArrayLength());
    }
}

[Collection(ApiCollection.Name)]
public class PersistenceGuardTests(TestApp app)
{
    [Fact]
    public async Task Database_triggers_make_audit_and_transactions_append_only()
    {
        var a = await app.CreateCompanyAsync();
        await app.DbAsync(async db =>
        {
            var ex1 = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("UPDATE AuditLogs SET Action = 'tampered'"));
            Assert.Contains("append-only", ex1.Message);
            var ex2 = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM CardTransactions WHERE Id = {0}", a.EmployeeTransactionId));
            Assert.Contains("immutable", ex2.Message);
        });
    }

    [Fact]
    public async Task Unique_active_membership_is_enforced_by_the_database()
    {
        var a = await app.CreateCompanyAsync();
        await app.DbAsync(async db =>
        {
            var role = await db.Roles.FirstAsync(r => r.Code == "EMPLOYEE");
            db.CompanyMemberships.Add(Domain.Entities.CompanyMembership.Create(a.EmployeeId, a.CompanyId, role.Id, DateOnly.FromDateTime(DateTime.UtcNow)));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Health_endpoints()
    {
        var c = app.Client();
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/v1/system/info")).StatusCode);
    }
}
