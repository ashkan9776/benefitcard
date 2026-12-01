using System.Security.Cryptography;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using BenefitCard.Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Infrastructure.Persistence.Seeding;

public sealed class DemoOptions
{
    public const string Section = "DemoMode";
    /// <summary>Seeds clearly-labelled demo data. Refused in Production.</summary>
    public bool Enabled { get; set; }
}

/// <summary>
/// DEMO DATA ONLY (Development). All transactions are IsSimulated=true / Source="demo-seed" and all balances are
/// flagged simulated, so the UI labels them. Demo logins use OTP exactly like real users — nothing is bypassed.
/// Mobiles: owner 09120000001, owner 09120000002, owner 09120000003, multi-company user 09120000010, employees 091200001xx.
/// </summary>
public sealed class DemoSeeder(AppDbContext db, TimeProvider clock, ILogger<DemoSeeder> logger)
{
    public const string Source = "demo-seed";

    private static readonly string[] FirstNames = ["علی", "زهرا", "محمد", "فاطمه", "حسین", "مریم", "امیر", "نرگس", "مهدی", "الهام", "رضا", "سمیرا", "حمید", "لیلا", "کاوه", "پریسا", "بهزاد", "نیلوفر", "سعید", "آزاده", "پویا", "شیما", "آرش", "مینا"];
    private static readonly string[] LastNames = ["محمدی", "حسینی", "رضایی", "کریمی", "موسوی", "احمدی", "جعفری", "صادقی", "رحیمی", "نوری", "کاظمی", "قاسمی"];
    private static readonly string[] Merchants = ["فروشگاه افق کوروش", "هایپرمی", "فروشگاه شهروند", "فروشگاه رفاه", "داروخانه دکتر شریعتی", "جانبو", "نانوایی سنگک", "میوه‌فروشی تره‌بار"];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.CardTransactions.IgnoreQueryFilters().AnyAsync(t => t.Source == Source, ct))
        {
            logger.LogInformation("Demo data already present");
            return;
        }

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var roles = await db.Roles.ToDictionaryAsync(r => r.Code, ct);

        async Task<User> UserAsync(string mobile, string name)
        {
            var u = await db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Mobile == mobile, ct);
            if (u is not null) return u;
            u = User.Create(mobile, name, NationalCode(mobile));
            db.Users.Add(u);
            return u;
        }

        var companyDefs = new[]
        {
            (Type: CompanyType.Legal, Name: "شرکت فناوری نوآوران پارس", Owner: ("09120000001", "مریم احمدی"), Reg: "512340"),
            (Type: CompanyType.Legal, Name: "گروه صنعتی البرز", Owner: ("09120000002", "رضا کریمی"), Reg: "604411"),
            (Type: CompanyType.Individual, Name: "فروشگاه زنجیره‌ای امید", Owner: ("09120000003", "علی رضایی"), Reg: ""),
        };

        var companies = new List<Company>();
        var employeeSeq = 100;
        var allCards = new List<(Card Card, bool Active)>();
        var batch = new CardBatch
        {
            IdempotencyKey = "demo-seed", Quantity = 0, ExpirationDate = today.AddYears(2), CreatedAt = now, RequestFingerprint = "demo",
        };

        for (var ci = 0; ci < companyDefs.Length; ci++)
        {
            var def = companyDefs[ci];
            var owner = await UserAsync(def.Owner.Item1, def.Owner.Item2);
            batch.CreatedByUserId = owner.Id;
            var nationalId = def.Type == CompanyType.Legal ? LegalId($"1032{ci + 1:000000}") : NationalCode($"0{ci + 1:000000000}")!;
            var company = await db.Companies.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.NationalId == nationalId, ct);
            if (company is null)
            {
                company = Company.Create(def.Type, def.Name, nationalId, def.Type == CompanyType.Legal ? def.Reg : null, def.Owner.Item1, "تهران، خیابان ولیعصر، پلاک " + (100 + ci));
                company.SetOwner(owner.Id);
                db.Companies.Add(company);
                db.CompanyMemberships.Add(CompanyMembership.Create(owner.Id, company.Id, roles[RoleCodes.CompanyOwner].Id, today.AddMonths(-10)));
            }
            companies.Add(company);

            for (var e = 0; e < 8; e++)
            {
                var mobile = $"091200{employeeSeq++:00000}";
                var name = $"{FirstNames[(ci * 8 + e) % FirstNames.Length]} {LastNames[(ci * 5 + e) % LastNames.Length]}";
                var emp = await UserAsync(mobile, name);
                db.CompanyMemberships.Add(CompanyMembership.Create(emp.Id, company.Id, roles[RoleCodes.Employee].Id, today.AddMonths(-8), $"EMP-{ci + 1}{e + 1:00}", e % 3 == 0 ? "کارشناس" : "کارمند"));

                var card = Card.Create(CardSerial.Generate(), today.AddMonths(18 + e), batch.Id, "کارت رفاهی");
                card.AssignToUser(company.Id, emp.Id);
                card.ChangeStatus(CardStatus.Active, now.AddMonths(-7));
                if (e == 6) card.ChangeStatus(CardStatus.Suspended, now);
                card.UpdateBalance(RandomNumberGenerator.GetInt32(5, 400) * 100_000m, Source, simulated: true, now);
                db.Cards.Add(card);
                allCards.Add((card, e != 6));
            }

            // Unassigned stock held by the company, and one expired card.
            for (var k = 0; k < 4; k++)
            {
                var stock = Card.Create(CardSerial.Generate(), today.AddYears(2), batch.Id);
                stock.AssignToCompany(company.Id);
                db.Cards.Add(stock);
            }
        }

        // A user with memberships in two companies and different roles.
        var multi = await UserAsync("09120000010", "سارا محمدی");
        db.CompanyMemberships.Add(CompanyMembership.Create(multi.Id, companies[0].Id, roles[RoleCodes.CompanyManager].Id, today.AddMonths(-6)));
        db.CompanyMemberships.Add(CompanyMembership.Create(multi.Id, companies[1].Id, roles[RoleCodes.Employee].Id, today.AddMonths(-6)));
        var multiCard = Card.Create(CardSerial.Generate(), today.AddYears(1), batch.Id, "کارت رفاهی");
        multiCard.AssignToUser(companies[1].Id, multi.Id);
        multiCard.ChangeStatus(CardStatus.Active, now.AddMonths(-5));
        multiCard.UpdateBalance(12_500_000m, Source, simulated: true, now);
        db.Cards.Add(multiCard);
        allCards.Add((multiCard, true));

        // Unallocated system stock
        for (var k = 0; k < 10; k++) db.Cards.Add(Card.Create(CardSerial.Generate(), today.AddYears(3), batch.Id));

        batch.Quantity = db.ChangeTracker.Entries<Card>().Count();
        db.CardBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        // Simulated transaction history (last ~6 months)
        var txCount = 0;
        foreach (var (card, _) in allCards)
        {
            var n = RandomNumberGenerator.GetInt32(8, 22);
            for (var i = 0; i < n; i++)
            {
                var date = now.AddDays(-RandomNumberGenerator.GetInt32(0, 180)).AddMinutes(-RandomNumberGenerator.GetInt32(0, 1440));
                var type = i == 0 ? TransactionType.Charge : RandomNumberGenerator.GetInt32(0, 12) == 0 ? TransactionType.Refund : TransactionType.Purchase;
                db.CardTransactions.Add(new CardTransaction
                {
                    BenefitCardId = card.Id, CardSerialMasked = CardSerial.Mask(card.SerialNumber), CompanyId = card.CompanyId, UserId = card.AssignedUserId,
                    Amount = type == TransactionType.Charge ? 20_000_000m : RandomNumberGenerator.GetInt32(3, 250) * 10_000m,
                    TransactionType = type,
                    Status = RandomNumberGenerator.GetInt32(0, 20) == 0 ? TransactionStatus.Failed : TransactionStatus.Completed,
                    TransactionDate = type == TransactionType.Charge ? now.AddDays(-182) : date,
                    MerchantName = type == TransactionType.Charge ? "شارژ دوره‌ای کارفرما" : Merchants[RandomNumberGenerator.GetInt32(0, Merchants.Length)],
                    ReferenceNumber = $"DEMO{RandomNumberGenerator.GetInt32(10_000_000, 99_999_999)}{txCount:00000}",
                    Source = Source, IsSimulated = true, CreatedAt = now,
                });
                txCount++;
            }
        }

        // One expired card (expiration in the past) for the expiry reports.
        var expired = Card.Create(CardSerial.Generate(), today.AddDays(30), batch.Id, "کارت قدیمی");
        expired.AssignToUser(companies[0].Id, allCards[0].Card.AssignedUserId!.Value);
        expired.ChangeStatus(CardStatus.Active, now.AddYears(-1));
        expired.ChangeStatus(CardStatus.Expired, now);
        db.Cards.Add(expired);
        db.Entry(expired).Property(c => c.ExpirationDate).CurrentValue = today.AddDays(-20);

        await db.SaveChangesAsync(ct);
        logger.LogWarning("DEMO data seeded: {Companies} companies, {Cards} cards, {Tx} SIMULATED transactions", companies.Count, allCards.Count, txCount);
    }

    /// <summary>Deterministic valid 10-digit national code derived from digits of the seed.</summary>
    private static string? NationalCode(string seed)
    {
        var digits = new string(seed.Where(char.IsAsciiDigit).ToArray());
        var body = digits.Length >= 9 ? digits[^9..] : digits.PadLeft(9, '1');
        if (body.Distinct().Count() == 1) body = "1" + body[1..];
        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (body[i] - '0') * (10 - i);
        var r = sum % 11;
        var check = r < 2 ? r : 11 - r;
        return body + check;
    }

    private static string LegalId(string first10)
    {
        int[] coefficients = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
        var d = (first10[9] - '0') + 2;
        var sum = 0;
        for (var i = 0; i < 10; i++) sum += ((first10[i] - '0') + d) * coefficients[i];
        var r = sum % 11;
        if (r == 10) r = 0;
        return first10 + r;
    }
}
