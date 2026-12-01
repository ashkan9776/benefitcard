using System.Net;
using System.Net.Http.Json;
using BenefitCard.Domain.Enums;
using BenefitCard.Tests.Shared;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.SecurityTests;

/// <summary>The 18 critical authorization scenarios (numbered as in the requirements) plus token/CSRF hardening.</summary>
[Collection(ApiCollection.Name)]
public class AuthorizationSecurityTests(TestApp app)
{
    // 1 + 5: Company A manager cannot read Company B cards, by list or by tampering with the id in the URL.
    [Fact]
    public async Task S01_S05_company_manager_cannot_access_other_company_cards()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var client = await app.LoginAsync(a.OwnerMobile);

        var list = await client.GetDataAsync("/api/v1/company/cards?pageSize=100");
        var ids = list.Items().Select(x => x.Id()).ToList();
        Assert.Contains(a.EmployeeCardId, ids);
        Assert.DoesNotContain(b.EmployeeCardId, ids);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/company/cards/{b.EmployeeCardId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/company/cards/{b.EmployeeCardId}/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/company/members/{b.EmployeeMembershipId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/company/cards/{Guid.NewGuid()}")).StatusCode);
    }

    // 2: Company A manager cannot read Company B transactions.
    [Fact]
    public async Task S02_company_manager_cannot_access_other_company_transactions()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var client = await app.LoginAsync(a.OwnerMobile);
        var list = await client.GetDataAsync("/api/v1/company/transactions?pageSize=100");
        Assert.All(list.Items(), t => Assert.Equal(a.CompanyId, t.GetProperty("companyId").GetGuid()));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/company/transactions/{b.EmployeeTransactionId}")).StatusCode);
    }

    // 3 + 4: An employee cannot read another employee's cards or transactions.
    [Fact]
    public async Task S03_S04_employee_cannot_access_other_employee_data()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var client = await app.LoginAsync(a.EmployeeMobile);

        var cards = await client.GetDataAsync("/api/v1/me/cards");
        Assert.Equal([a.EmployeeCardId], cards.Items().Select(x => x.Id()).ToList());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/me/cards/{a.OwnerCardId}")).StatusCode);   // colleague
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/me/cards/{b.EmployeeCardId}")).StatusCode); // other company
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/me/transactions/{b.EmployeeTransactionId}")).StatusCode);

        var tx = await client.GetDataAsync("/api/v1/me/transactions?pageSize=100");
        Assert.All(tx.Items(), t => Assert.Equal(a.EmployeeId, t.GetProperty("userId").GetGuid()));
        // Personal endpoints ignore a userId filter entirely.
        var tampered = await client.GetDataAsync($"/api/v1/me/transactions?userId={b.EmployeeId}");
        Assert.All(tampered.Items(), t => Assert.Equal(a.EmployeeId, t.GetProperty("userId").GetGuid()));
    }

    // 6: Supplying another CompanyId in query/body/context never widens access.
    [Fact]
    public async Task S06_client_supplied_company_id_is_ignored_or_rejected()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var client = await app.LoginAsync(a.OwnerMobile);

        var cards = await client.GetDataAsync($"/api/v1/company/cards?companyId={b.CompanyId}&pageSize=100");
        Assert.All(cards.Items(), c => Assert.Equal(a.CompanyId, c.GetProperty("companyId").GetGuid()));

        var report = await client.GetDataAsync($"/api/v1/company/reports/cards?companyId={b.CompanyId}&pageSize=100");
        Assert.Equal(3, report.GetProperty("totalCount").GetInt32());

        var ctx = await client.PostAsync("/api/v1/auth/select-context", new { companyId = b.CompanyId });
        Assert.Equal(HttpStatusCode.Forbidden, ctx.StatusCode);
        // Still bound to A afterwards.
        var dash = await client.GetDataAsync("/api/v1/company/dashboard");
        Assert.Equal(a.CompanyId, dash.GetProperty("companyId").GetGuid());
    }

    // 7: Inactive users cannot authenticate, and existing sessions die immediately on deactivation.
    [Fact]
    public async Task S07_inactive_user_cannot_authenticate()
    {
        var a = await app.CreateCompanyAsync();
        var session = await app.LoginAsync(a.EmployeeMobile);
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/v1/me/dashboard")).StatusCode);

        var admin = await app.AdminAsync();
        (await admin.PatchAsync($"/api/v1/admin/users/{a.EmployeeId}/status", new { isActive = false, reason = "test" })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/v1/me/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.PostAsync("/api/v1/auth/refresh", null)).StatusCode);

        await app.ResetOtpCooldownAsync(a.EmployeeMobile);
        var fresh = app.Client();
        var before = TestApp.OtpFor(a.EmployeeMobile);
        var req = await fresh.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode); // generic response (no enumeration)
        Assert.Equal(before, TestApp.OtpFor(a.EmployeeMobile)); // …but no new SMS was sent
        var verify = await fresh.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code = before ?? "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
    }

    // 8: An inactive membership loses company access on the very next request.
    [Fact]
    public async Task S08_inactive_membership_cannot_access_company()
    {
        var a = await app.CreateCompanyAsync();
        var owner = await app.LoginAsync(a.OwnerMobile);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/v1/company/dashboard")).StatusCode);

        await app.DbAsync(async db =>
        {
            var m = await db.CompanyMemberships.SingleAsync(x => x.UserId == a.OwnerId && x.CompanyId == a.CompanyId);
            m.Deactivate(DateOnly.FromDateTime(DateTime.UtcNow));
            await db.SaveChangesAsync();
        });
        var res = await owner.GetAsync("/api/v1/company/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("COMPANY_CONTEXT_REQUIRED", await ApiClient.ErrorCodeAsync(res));
    }

    // 9: Expired OTPs are rejected.
    [Fact]
    public async Task S09_expired_otp_rejected()
    {
        var a = await app.CreateCompanyAsync();
        var c = app.Client();
        await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        var code = TestApp.OtpFor(a.EmployeeMobile)!;
        await app.DbAsync(db => db.OtpRequests.Where(o => o.Mobile == a.EmployeeMobile)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1))));
        var res = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("INVALID_OTP", await ApiClient.ErrorCodeAsync(res));
    }

    // 10: An OTP cannot be used twice.
    [Fact]
    public async Task S10_otp_cannot_be_reused()
    {
        var a = await app.CreateCompanyAsync();
        var c = app.Client();
        await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        var code = TestApp.OtpFor(a.EmployeeMobile)!;
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code })).StatusCode);
        var replay = await app.Client().PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    // 11: Excessive attempts invalidate the code, even if the right code is sent afterwards.
    [Fact]
    public async Task S11_excessive_otp_attempts_blocked()
    {
        var a = await app.CreateCompanyAsync();
        var c = app.Client();
        await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        var code = TestApp.OtpFor(a.EmployeeMobile)!;
        var wrong = code == "111111" ? "222222" : "111111";
        HttpResponseMessage last = null!;
        for (var i = 0; i < 5; i++) last = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code = wrong });
        Assert.Equal("OTP_ATTEMPTS_EXCEEDED", await ApiClient.ErrorCodeAsync(last));
        var correct = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code });
        Assert.Equal(HttpStatusCode.BadRequest, correct.StatusCode);
    }

    [Fact]
    public async Task S11b_otp_request_is_throttled()
    {
        var a = await app.CreateCompanyAsync();
        var c = app.Client();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile })).StatusCode);
        var again = await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        Assert.Equal((HttpStatusCode)429, again.StatusCode);
        Assert.True(again.Headers.RetryAfter is not null);
    }

    // 12: System admin sees system-wide data regardless of membership.
    [Fact]
    public async Task S12_system_admin_has_system_wide_access()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/admin/cards/{a.EmployeeCardId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/v1/admin/cards/{b.EmployeeCardId}")).StatusCode);
        var detail = await admin.GetDataAsync($"/api/v1/admin/cards/{b.EmployeeCardId}");
        Assert.Equal(16, detail.GetProperty("serial").GetString()!.Length); // full serial only for admins
    }

    // 13: Company managers and employees cannot call system admin APIs.
    [Theory]
    [InlineData("GET", "/api/v1/admin/companies")]
    [InlineData("GET", "/api/v1/admin/users")]
    [InlineData("GET", "/api/v1/admin/cards")]
    [InlineData("GET", "/api/v1/admin/audit-logs")]
    [InlineData("GET", "/api/v1/admin/settings")]
    [InlineData("POST", "/api/v1/admin/cards/bulk-create")]
    [InlineData("POST", "/api/v1/admin/sms/bulk")]
    public async Task S13_company_manager_cannot_access_admin_apis(string method, string url)
    {
        var a = await app.CreateCompanyAsync();
        var client = await app.LoginAsync(a.OwnerMobile);
        var res = method == "GET" ? await client.GetAsync(url) : await client.PostAsync(url, new { quantity = 1, idempotencyKey = "x", recipientType = "mobiles", mobiles = new[] { "09120000000" }, body = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        var denied = await app.DbAsync(db => db.AuditLogs.AnyAsync(l => l.Action == "authorization.denied" && l.ActorUserId == a.OwnerId));
        Assert.True(denied, "permission failures must be audited");
    }

    // 14: Exports enforce the same authorization and tenant scope as the screen.
    [Fact]
    public async Task S14_exports_enforce_authorization_and_scope()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();

        var employee = await app.LoginAsync(a.EmployeeMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsync("/api/v1/company/reports/export", new { reportCode = "cards", format = "xlsx" })).StatusCode);

        var owner = await app.LoginAsync(a.OwnerMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync("/api/v1/admin/reports/export", new { reportCode = "cards", format = "xlsx" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsync("/api/v1/company/reports/export", new { reportCode = "audit", format = "xlsx" })).StatusCode);

        var res = await owner.PostAsync("/api/v1/company/reports/export", new { reportCode = "cards", format = "xlsx", filters = new { companyId = b.CompanyId } });
        res.EnsureSuccessStatusCode();
        using var wb = new XLWorkbook(await res.Content.ReadAsStreamAsync());
        var text = string.Join("|", wb.Worksheet(1).CellsUsed().Select(c => c.GetString()));
        var bName = await app.DbAsync(db => db.Companies.Where(c => c.Id == b.CompanyId).Select(c => c.Name).SingleAsync());
        Assert.DoesNotContain(bName, text);
        Assert.Contains("•", text); // non-admin exports contain masked serials only
    }

    // 15: Bulk operations validate every card; one bad card aborts the whole operation.
    [Fact]
    public async Task S15_bulk_assignment_is_checked_per_card_and_atomic()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var res = await admin.PostAsync("/api/v1/admin/cards/assign", new { cardIds = new[] { a.StockCardId, b.EmployeeCardId }, companyId = a.CompanyId, userId = a.EmployeeId });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        var stockAfter = await app.DbAsync(db => db.Cards.SingleAsync(c => c.Id == a.StockCardId));
        Assert.Null(stockAfter.AssignedUserId); // nothing was applied

        var owner = await app.LoginAsync(a.OwnerMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync("/api/v1/admin/cards/assign", new { cardIds = new[] { a.StockCardId }, companyId = a.CompanyId })).StatusCode);
    }

    // 16: Role escalation is impossible.
    [Fact]
    public async Task S16_role_escalation_is_impossible()
    {
        var a = await app.CreateCompanyAsync();
        var owner = await app.LoginAsync(a.OwnerMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PutAsync($"/api/v1/admin/users/{a.OwnerId}/system-roles", new { roleCodes = new[] { "SYSTEM_ADMIN" } })).StatusCode);

        // Employees cannot open the company panel even by selecting the company.
        var employee = await app.LoginAsync(a.EmployeeMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsync("/api/v1/auth/select-context", new { companyId = a.CompanyId })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/v1/company/dashboard")).StatusCode);

        // Even an admin cannot grant system permissions through a company membership.
        var admin = await app.AdminAsync();
        var m = await admin.GetDataAsync($"/api/v1/admin/companies/{a.CompanyId}/members/{a.EmployeeMembershipId}");
        var upd = await admin.PutAsync($"/api/v1/admin/companies/{a.CompanyId}/members/{a.EmployeeMembershipId}", new
        {
            roleCode = "EMPLOYEE", extraPermissions = new[] { "cards.create" }, rowVersion = m.GetProperty("rowVersion").GetString(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, upd.StatusCode);
        // …and SYSTEM_ADMIN is not a company role.
        var add = await admin.PostAsync($"/api/v1/admin/companies/{a.CompanyId}/members", new { mobile = TestApp.NewMobile(), fullName = "نفر جدید", roleCode = "SYSTEM_ADMIN" });
        Assert.Equal(HttpStatusCode.BadRequest, add.StatusCode);
    }

    // 17: A card cannot be assigned to a user who is not an active member of the target company.
    [Fact]
    public async Task S17_card_cannot_be_assigned_to_non_member()
    {
        var a = await app.CreateCompanyAsync(); var b = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var res = await admin.PostAsync("/api/v1/admin/cards/assign", new { cardIds = new[] { a.StockCardId }, companyId = a.CompanyId, userId = b.EmployeeId });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("NOT_A_MEMBER", await ApiClient.ErrorCodeAsync(res));
    }

    // 18: Invalid or unauthorized status transitions are rejected.
    [Fact]
    public async Task S18_invalid_status_transitions_rejected()
    {
        var a = await app.CreateCompanyAsync();
        var admin = await app.AdminAsync();
        var r1 = await admin.PatchAsync($"/api/v1/admin/cards/{a.StockCardId}/status", new { status = "Suspended", reason = "x" });
        Assert.Equal(HttpStatusCode.Conflict, r1.StatusCode);
        var r2 = await admin.PatchAsync($"/api/v1/admin/cards/{a.StockCardId}/status", new { status = "Active" });
        Assert.Equal("CARD_REQUIRES_HOLDER", await ApiClient.ErrorCodeAsync(r2));
        (await admin.PatchAsync($"/api/v1/admin/cards/{a.StockCardId}/status", new { status = "Cancelled", reason = "x" })).EnsureSuccessStatusCode();
        var r3 = await admin.PatchAsync($"/api/v1/admin/cards/{a.StockCardId}/status", new { status = "Active" });
        Assert.Equal("INVALID_STATUS_TRANSITION", await ApiClient.ErrorCodeAsync(r3));

        var owner = await app.LoginAsync(a.OwnerMobile);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PatchAsync($"/api/v1/admin/cards/{a.EmployeeCardId}/status", new { status = "Suspended", reason = "x" })).StatusCode);
    }
}

[Collection(ApiCollection.Name)]
public class TokenSecurityTests(TestApp app)
{
    [Fact]
    public async Task Unauthenticated_requests_are_denied_by_default()
    {
        var c = app.Client();
        foreach (var url in new[] { "/api/v1/auth/me", "/api/v1/me/cards", "/api/v1/company/cards", "/api/v1/admin/cards" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Tokens_are_httponly_cookies_never_in_body()
    {
        var a = await app.CreateCompanyAsync();
        var c = app.Client();
        await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile });
        var res = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile = a.EmployeeMobile, code = TestApp.OtpFor(a.EmployeeMobile) });
        var setCookies = res.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(setCookies, s => s.StartsWith("bc_at=") && s.Contains("httponly", StringComparison.OrdinalIgnoreCase) && s.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(setCookies, s => s.StartsWith("bc_rt=") && s.Contains("path=/api/v1/auth", StringComparison.OrdinalIgnoreCase));
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("eyJ", body); // no JWT in the response body
    }

    [Fact]
    public async Task Refresh_rotates_and_reuse_revokes_session()
    {
        var a = await app.CreateCompanyAsync();
        var c = await app.LoginAsync(a.EmployeeMobile);
        var original = c.Cookies.GetCookies(new Uri("http://localhost/api/v1/auth/")).Single(x => x.Name == "bc_rt").Value;

        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
        var rotated = c.Cookies.GetCookies(new Uri("http://localhost/api/v1/auth/")).Single(x => x.Name == "bc_rt").Value;
        Assert.NotEqual(original, rotated);

        // Replaying the old token after the grace window = theft → whole session revoked.
        await app.DbAsync(db => db.RefreshTokens.Where(t => t.RevokedAt != null)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow.AddMinutes(-5))));
        var attacker = app.Client();
        attacker.Cookies.Add(new Uri("http://localhost/api/v1/auth/"), new Cookie("bc_rt", original, "/api/v1/auth"));
        attacker.Cookies.Add(new Uri("http://localhost/"), new Cookie("bc_csrf", "attacker-controlled", "/")); // passes double-submit; token is still dead
        var stolen = await attacker.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, stolen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me/cards")).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_session()
    {
        var a = await app.CreateCompanyAsync();
        var c = await app.LoginAsync(a.EmployeeMobile);
        var token = c.Cookies.GetCookies(new Uri("http://localhost/")).Single(x => x.Name == "bc_at").Value;
        Assert.Equal(HttpStatusCode.NoContent, (await c.PostAsync("/api/v1/auth/logout", null)).StatusCode);

        var replay = app.Client();
        replay.Http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/v1/me/cards")).StatusCode);
    }

    [Fact]
    public async Task Forged_or_tampered_tokens_are_rejected()
    {
        var c = app.Client();
        c.Http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",
            "eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiIwMDAwMDAwMC0wMDAwLTAwMDAtMDAwMC0wMDAwMDAwMDAwMDAifQ.");
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/v1/me/cards")).StatusCode);
    }

    [Fact]
    public async Task Cookie_authenticated_writes_require_csrf_token()
    {
        var a = await app.CreateCompanyAsync();
        var c = await app.LoginAsync(a.OwnerMobile);
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/select-context") { Content = JsonContent.Create(new { companyId = a.CompanyId }) };
        req.Headers.Add("X-Skip-Csrf", "1");
        var res = await c.Http.SendAsync(req);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("CSRF_FAILED", await ApiClient.ErrorCodeAsync(res));
    }

    [Fact]
    public async Task Otp_and_tokens_are_never_stored_in_plaintext()
    {
        var a = await app.CreateCompanyAsync();
        var c = await app.LoginAsync(a.EmployeeMobile);
        var code = TestApp.OtpFor(a.EmployeeMobile)!;
        var rt = c.Cookies.GetCookies(new Uri("http://localhost/api/v1/auth/")).Single(x => x.Name == "bc_rt").Value;
        var leaked = await app.DbAsync(async db =>
            await db.OtpRequests.AnyAsync(o => o.CodeHash.Contains(code))
            || await db.SmsMessages.AnyAsync(m => m.Mobile == a.EmployeeMobile && m.Body.Contains(code))
            || await db.RefreshTokens.AnyAsync(t => t.TokenHash == rt)
            || await db.AuditLogs.AnyAsync(l => (l.NewValues ?? "").Contains(code) || (l.Details ?? "").Contains(code)));
        Assert.False(leaked);
    }

    [Fact]
    public async Task Request_otp_response_does_not_reveal_whether_user_exists()
    {
        var c = app.Client();
        var a = await app.CreateCompanyAsync();
        var known = await (await c.PostAsync("/api/v1/auth/request-otp", new { mobile = a.EmployeeMobile })).Content.ReadAsStringAsync();
        var unknown = await (await c.PostAsync("/api/v1/auth/request-otp", new { mobile = TestApp.NewMobile() })).Content.ReadAsStringAsync();
        static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, "\"requestId\":\"[^\"]*\"", "");
        Assert.Equal(Strip(known), Strip(unknown));
    }
}
