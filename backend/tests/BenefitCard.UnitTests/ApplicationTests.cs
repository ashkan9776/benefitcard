using BenefitCard.Application.Common;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Application.Features.Notifications;
using BenefitCard.Application.Interfaces;
using BenefitCard.Application.Validators;
using BenefitCard.Contracts.Companies;
using BenefitCard.Contracts.Sms;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using BenefitCard.Infrastructure.Authentication;
using BenefitCard.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BenefitCard.UnitTests;

public class OtpAndHashingTests
{
    [Fact]
    public void Otp_codes_are_fixed_length_digits_and_varied()
    {
        var codes = Enumerable.Range(0, 2000).Select(_ => AuthService.GenerateCode(6)).ToList();
        Assert.All(codes, c => { Assert.Equal(6, c.Length); Assert.True(c.All(char.IsAsciiDigit)); });
        Assert.True(codes.Distinct().Count() > 1900);
    }

    [Fact]
    public void Hmac_hasher_verifies_and_never_returns_plaintext()
    {
        var h = new HmacSecretHasher(Options.Create(new SecurityOptions { HashingKey = new string('k', 40) }));
        var hash = h.Hash("otp:abc:123456");
        Assert.DoesNotContain("123456", hash);
        Assert.True(h.Verify("otp:abc:123456", hash));
        Assert.False(h.Verify("otp:abc:123457", hash));
    }

    [Fact]
    public void Hasher_rejects_short_keys() =>
        Assert.Throws<InvalidOperationException>(() => new HmacSecretHasher(Options.Create(new SecurityOptions { HashingKey = "short" })));

    [Fact]
    public void Jwt_options_reject_weak_key() => Assert.Throws<InvalidOperationException>(() => new JwtOptions { SigningKey = "weak" }.Validate());

    [Fact]
    public void Refresh_tokens_are_random_and_hashed()
    {
        var svc = new TokenService(Options.Create(new JwtOptions { SigningKey = new string('s', 40) }), TimeProvider.System);
        var a = svc.CreateRefreshToken(); var b = svc.CreateRefreshToken();
        Assert.NotEqual(a.RawToken, b.RawToken);
        Assert.Equal(a.Hash, svc.HashRefreshToken(a.RawToken));
        Assert.NotEqual(a.RawToken, a.Hash);
    }
}

public class ValidatorTests
{
    private static CreateCompanyRequest Req(CompanyType t, string nid, string? reg) =>
        new(t, "شرکت", nid, reg, "09121234567", null, new CompanyOwnerInput("09127654321", "مدیر شرکت", null), null);

    [Fact]
    public void Legal_company_requires_registration_number_and_valid_id()
    {
        var v = new CreateCompanyValidator();
        Assert.True(v.Validate(Req(CompanyType.Legal, "10101589538", "123")).IsValid);
        Assert.False(v.Validate(Req(CompanyType.Legal, "10101589538", null)).IsValid);
        Assert.False(v.Validate(Req(CompanyType.Legal, "0499370899", "123")).IsValid);
    }

    [Fact]
    public void Individual_company_uses_national_code()
    {
        var v = new CreateCompanyValidator();
        Assert.True(v.Validate(Req(CompanyType.Individual, "0499370899", null)).IsValid);
        Assert.False(v.Validate(Req(CompanyType.Individual, "10101589538", null)).IsValid);
    }

    [Fact]
    public void Send_sms_requires_exactly_one_recipient()
    {
        var v = new SendSmsValidator();
        Assert.False(v.Validate(new SendSmsRequest(null, null, null, "سلام")).IsValid);
        Assert.False(v.Validate(new SendSmsRequest(Guid.NewGuid(), "09121234567", null, "سلام")).IsValid);
        Assert.True(v.Validate(new SendSmsRequest(null, "09121234567", null, "سلام")).IsValid);
    }
}

public class HelperTests
{
    [Fact]
    public void Sms_segments_for_persian_and_latin()
    {
        Assert.Equal(1, SmsService.Segments(new string('a', 160)));
        Assert.Equal(2, SmsService.Segments(new string('a', 161)));
        Assert.Equal(1, SmsService.Segments(new string('س', 70)));
        Assert.Equal(2, SmsService.Segments(new string('س', 71)));
    }

    [Fact]
    public void Jalali_formatting_and_month_series()
    {
        Assert.Equal("1404/01/01", Jalali.FormatDate(new DateOnly(2025, 3, 21)));
        var months = Jalali.LastMonths(new DateTimeOffset(2025, 3, 25, 0, 0, 0, TimeSpan.Zero), 3);
        Assert.Equal([(1403, 11), (1403, 12), (1404, 1)], months);
        Assert.Equal(new DateTimeOffset(2025, 3, 20, 20, 30, 0, TimeSpan.Zero), Jalali.StartOfMonth(1404, 1));
    }

    [Fact]
    public void Paging_is_clamped()
    {
        Assert.Equal((1, 100), Paging.Normalize(new Contracts.PageQuery { Page = -3, PageSize = 5000 }));
        Assert.Equal((2, 1), Paging.Normalize(new Contracts.PageQuery { Page = 2, PageSize = 0 }));
    }
}

/// <summary>EF global tenant filters, verified on the InMemory provider (filters are provider-independent).</summary>
public class TenantFilterTests
{
    private static (AppDbContext Db, DataScope Scope) NewDb(string? name = null)
    {
        var scope = new DataScope();
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name ?? Guid.NewGuid().ToString()).Options, scope, TimeProvider.System);
        return (db, scope);
    }

    private static async Task<(Guid A, Guid B, Guid UserA)> SeedAsync(AppDbContext db, DataScope scope)
    {
        scope.UseSystem();
        var ua = User.Create("09121110001", "کاربر الف"); var ub = User.Create("09121110002", "کاربر ب");
        db.Users.AddRange(ua, ub);
        var a = Company.Create(CompanyType.Legal, "A", "10101589538", "1", "09121110001", null);
        var b = Company.Create(CompanyType.Individual, "B", "0499370899", null, "09121110002", null);
        db.Companies.AddRange(a, b);
        db.CompanyMemberships.Add(CompanyMembership.Create(ua.Id, a.Id, 1, new DateOnly(2020, 1, 1)));
        db.CompanyMemberships.Add(CompanyMembership.Create(ub.Id, b.Id, 1, new DateOnly(2020, 1, 1)));
        var ca = Card.Create(CardSerial.Generate(), new DateOnly(2030, 1, 1), null); ca.AssignToUser(a.Id, ua.Id);
        var cb = Card.Create(CardSerial.Generate(), new DateOnly(2030, 1, 1), null); cb.AssignToUser(b.Id, ub.Id);
        db.Cards.AddRange(ca, cb);
        await db.SaveChangesAsync();
        return (a.Id, b.Id, ua.Id);
    }

    [Fact]
    public async Task Default_scope_sees_no_tenant_rows()
    {
        var name = Guid.NewGuid().ToString();
        var (db, scope) = NewDb(name);
        await SeedAsync(db, scope);
        Assert.Equal(2, await db.Cards.CountAsync());
        var (fresh, _) = NewDb(name); // scope never set → DataScopeMode.None
        Assert.Equal(0, await fresh.Cards.CountAsync());
        Assert.Equal(0, await fresh.Users.CountAsync());
    }

    [Fact]
    public async Task Company_and_personal_scopes_are_isolated()
    {
        var (db, scope) = NewDb();
        var (a, b, userA) = await SeedAsync(db, scope);
        db.ChangeTracker.Clear();

        scope.UseCompany(a);
        Assert.All(await db.Cards.ToListAsync(), c => Assert.Equal(a, c.CompanyId));
        Assert.Single(await db.Cards.ToListAsync());
        Assert.Single(await db.Companies.ToListAsync());
        Assert.Empty(await db.Cards.Where(c => c.CompanyId == b).ToListAsync());

        scope.UsePersonal(userA);
        Assert.Single(await db.Cards.ToListAsync());
        Assert.Equal(userA, (await db.Users.SingleAsync()).Id);

        scope.UseSystem();
        Assert.Equal(2, await db.Cards.CountAsync());
    }

    [Fact]
    public async Task Audit_logs_and_transactions_cannot_be_modified()
    {
        var (db, scope) = NewDb();
        scope.UseSystem();
        var log = new AuditLog { Action = "x", Result = AuditResult.Success };
        db.AuditLogs.Add(log);
        await db.SaveChangesAsync();
        log.Action = "tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
