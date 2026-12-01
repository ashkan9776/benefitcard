using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using BenefitCard.Infrastructure.Persistence.Context;
using BenefitCard.Infrastructure.Sms;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace BenefitCard.Tests.Shared;

/// <summary>
/// One SQL Server container + one API host per test assembly. Real migrations, real auth pipeline, mock SMS,
/// inline background jobs. Tests create their own uniquely-numbered data so they do not interfere.
/// </summary>
public sealed class TestApp : IAsyncLifetime
{
    public const string AdminMobile = "09100000000";
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private static int _mobileSeq = 100000;
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        var cs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = "BenefitCardTests" }.ConnectionString;
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = cs,
            ["Jwt:SigningKey"] = "test-signing-key-0123456789-0123456789-abcdef",
            ["Security:HashingKey"] = "test-hashing-key-0123456789-0123456789-abcdef",
            ["AuthCookies:Secure"] = "false",
            ["Sms:Provider"] = "Mock",
            ["BackgroundJobs:Mode"] = "Inline",
            ["Database:MigrateOnStartup"] = "true",
            ["DemoMode:Enabled"] = "false",
            ["Seed:AdminMobile"] = AdminMobile,
            ["RateLimits:AuthPerMinute"] = "100000",
            ["RateLimits:GlobalPerMinute"] = "100000",
            ["Serilog:MinimumLevel:Default"] = "Warning",
            ["Swagger:Enabled"] = "true",
        };
        foreach (var (k, v) in settings) Environment.SetEnvironmentVariable(k.Replace(":", "__"), v);

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Testing"));
        _ = Factory.Server; // boot: migrations + reference data + admin bootstrap
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _sql.DisposeAsync();
    }

    public static string NewMobile() => $"0935{Interlocked.Increment(ref _mobileSeq):0000000}";

    public ApiClient Client()
    {
        var cookies = new CookieContainer();
        var http = Factory.CreateDefaultClient(new Uri("http://localhost"), new CsrfHandler(cookies), new CookieContainerHandler(cookies));
        return new ApiClient(http, cookies);
    }

    private ApiClient? _admin;
    private readonly SemaphoreSlim _adminLock = new(1, 1);

    /// <summary>One admin session per test run (OTP requests per number are rate-limited, by design).</summary>
    public async Task<ApiClient> AdminAsync()
    {
        await _adminLock.WaitAsync();
        try { return _admin ??= await LoginAsync(AdminMobile); }
        finally { _adminLock.Release(); }
    }

    /// <summary>Clears the resend cooldown for a number (simulates time passing) so a test can request a second OTP.</summary>
    public Task ResetOtpCooldownAsync(string mobile) => DbAsync(db => db.OtpRequests.Where(o => o.Mobile == mobile)
        .ExecuteUpdateAsync(u => u.SetProperty(o => o.CreatedAt, o => o.CreatedAt.AddMinutes(-2))));

    public async Task<ApiClient> LoginAsync(string mobile, Guid? selectCompany = null)
    {
        var c = Client();
        (await c.PostAsync("/api/v1/auth/request-otp", new { mobile })).EnsureSuccessStatusCode();
        var code = OtpFor(mobile) ?? throw new InvalidOperationException("No OTP sent to " + mobile);
        var res = await c.PostAsync("/api/v1/auth/verify-otp", new { mobile, code });
        if (res.StatusCode != HttpStatusCode.OK) throw new InvalidOperationException($"Login failed {res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        if (selectCompany is { } cid) (await c.PostAsync("/api/v1/auth/select-context", new { companyId = cid })).EnsureSuccessStatusCode();
        return c;
    }

    public static string? OtpFor(string mobile)
    {
        var entry = MockSmsProvider.LastFor(mobile);
        if (entry is null || !entry.Text.StartsWith("کد ورود")) return null;
        return Regex.Match(entry.Text, @"\d{6}").Value;
    }

    /// <summary>Direct database access with the System scope (test setup / assertions only).</summary>
    public async Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IDataScope>().UseSystem();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await work(db);
    }

    public Task DbAsync(Func<AppDbContext, Task> work) => DbAsync<int>(async db => { await work(db); return 0; });

    // ---------------- data builders ----------------

    public sealed record CompanyFixture(Guid CompanyId, string OwnerMobile, Guid OwnerId, string EmployeeMobile, Guid EmployeeId, Guid EmployeeMembershipId,
        Guid OwnerCardId, Guid EmployeeCardId, Guid EmployeeTransactionId, Guid StockCardId);

    private static int _companySeq = 100;

    /// <summary>Company with an owner (COMPANY_OWNER), an employee with an active card + one transaction, and an unassigned stock card.</summary>
    public Task<CompanyFixture> CreateCompanyAsync(string? name = null) => DbAsync(async db =>
    {
        var roles = await db.Roles.ToDictionaryAsync(r => r.Code);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var owner = User.Create(NewMobile(), "مالک آزمون");
        var employee = User.Create(NewMobile(), "کارمند آزمون");
        db.Users.AddRange(owner, employee);
        var seq = Interlocked.Increment(ref _companySeq);
        var company = Company.Create(CompanyType.Legal, name ?? $"شرکت آزمون {seq}", LegalId($"10{seq:00000000}"), "1234", owner.Mobile, null);
        company.SetOwner(owner.Id);
        db.Companies.Add(company);
        db.CompanyMemberships.Add(CompanyMembership.Create(owner.Id, company.Id, roles[RoleCodes.CompanyOwner].Id, today.AddDays(-1)));
        var em = CompanyMembership.Create(employee.Id, company.Id, roles[RoleCodes.Employee].Id, today.AddDays(-1));
        db.CompanyMemberships.Add(em);

        var ownerCard = NewCard(company.Id, owner.Id, active: true);
        var empCard = NewCard(company.Id, employee.Id, active: true);
        var stock = NewCard(company.Id, null, active: false);
        db.Cards.AddRange(ownerCard, empCard, stock);
        var tx = new CardTransaction
        {
            BenefitCardId = empCard.Id, CardSerialMasked = CardSerial.Mask(empCard.SerialNumber), CompanyId = company.Id, UserId = employee.Id,
            Amount = 150_000, TransactionType = TransactionType.Purchase, Status = TransactionStatus.Completed, TransactionDate = DateTimeOffset.UtcNow,
            MerchantName = "test", ReferenceNumber = "T" + Guid.NewGuid().ToString("N")[..20], Source = "test", IsSimulated = true,
        };
        db.CardTransactions.Add(tx);
        await db.SaveChangesAsync();
        return new CompanyFixture(company.Id, owner.Mobile, owner.Id, employee.Mobile, employee.Id, em.Id, ownerCard.Id, empCard.Id, tx.Id, stock.Id);
    });

    public static Card NewCard(Guid? companyId, Guid? userId, bool active)
    {
        var card = Card.Create(CardSerial.Generate(), DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1), null);
        if (companyId is { } c && userId is { } u) card.AssignToUser(c, u);
        else if (companyId is { } c2) card.AssignToCompany(c2);
        if (active) card.ChangeStatus(CardStatus.Active, DateTimeOffset.UtcNow);
        return card;
    }

    public static string LegalId(string first10)
    {
        int[] k = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
        var d = (first10[9] - '0') + 2;
        var sum = 0;
        for (var i = 0; i < 10; i++) sum += ((first10[i] - '0') + d) * k[i];
        var r = sum % 11;
        return first10 + (r == 10 ? 0 : r);
    }

    public static string NationalCode(string first9)
    {
        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (first9[i] - '0') * (10 - i);
        var r = sum % 11;
        return first9 + (r < 2 ? r : 11 - r);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TestApp>
{
    public const string Name = "api";
}

/// <summary>Mirrors the browser client: echoes the readable bc_csrf cookie into the X-CSRF-Token header.</summary>
public sealed class CsrfHandler(CookieContainer cookies) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Method != HttpMethod.Get && request.RequestUri is not null && !request.Headers.Contains("X-Skip-Csrf"))
        {
            var token = cookies.GetCookies(new Uri("http://localhost/")).FirstOrDefault(c => c.Name == "bc_csrf")?.Value;
            if (token is not null) request.Headers.TryAddWithoutValidation("X-CSRF-Token", token);
        }
        request.Headers.Remove("X-Skip-Csrf");
        return base.SendAsync(request, ct);
    }
}

public sealed class ApiClient(HttpClient http, CookieContainer cookies)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    public HttpClient Http => http;
    public CookieContainer Cookies => cookies;

    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);
    public Task<HttpResponseMessage> PostAsync(string url, object? body) => http.PostAsJsonAsync(url, body, Json);
    public Task<HttpResponseMessage> PutAsync(string url, object body) => http.PutAsJsonAsync(url, body, Json);
    public Task<HttpResponseMessage> PatchAsync(string url, object body) => http.PatchAsJsonAsync(url, body, Json);

    public async Task<JsonElement> DataAsync(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new InvalidOperationException($"{(int)res.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("data");
    }

    public async Task<JsonElement> GetDataAsync(string url) => await DataAsync(await GetAsync(url));

    public static async Task<string> ErrorCodeAsync(HttpResponseMessage res) =>
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetProperty("code").GetString()!;
}

public static class JsonExt
{
    public static IEnumerable<JsonElement> Items(this JsonElement page) => page.GetProperty("items").EnumerateArray();
    public static Guid Id(this JsonElement e) => e.GetProperty("id").GetGuid();
}
