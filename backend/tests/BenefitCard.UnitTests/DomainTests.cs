using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.Exceptions;
using BenefitCard.Domain.Rules;
using BenefitCard.Domain.ValueObjects;

namespace BenefitCard.UnitTests;

public class MobileNumberTests
{
    [Theory]
    [InlineData("09123456789", "09123456789")]
    [InlineData("9123456789", "09123456789")]
    [InlineData("+989123456789", "09123456789")]
    [InlineData("00989123456789", "09123456789")]
    [InlineData("989123456789", "09123456789")]
    [InlineData("۰۹۱۲۳۴۵۶۷۸۹", "09123456789")]
    [InlineData("٠٩١٢٣٤٥٦٧٨٩", "09123456789")]
    [InlineData(" 0912-345-6789 ", "09123456789")]
    public void Normalizes_valid_formats(string input, string expected)
    {
        Assert.True(MobileNumber.TryNormalize(input, out var n));
        Assert.Equal(expected, n);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0812345678")]
    [InlineData("091234567890")]
    [InlineData("0912345678a")]
    [InlineData("02112345678")]
    [InlineData("0912 345 67")]
    public void Rejects_invalid(string? input) => Assert.False(MobileNumber.TryNormalize(input, out _));

    [Fact]
    public void Masks_middle_digits() => Assert.Equal("0912***6789", MobileNumber.Mask("09123456789"));
}

public class IranianIdTests
{
    [Theory]
    [InlineData("0499370899", true)]
    [InlineData("0790419904", true)]
    [InlineData("0499370898", false)]
    [InlineData("1111111111", false)]
    [InlineData("123", false)]
    public void National_code(string code, bool valid) => Assert.Equal(valid, IranianIds.IsValidNationalCode(code));

    [Fact]
    public void Legal_national_id_checksum()
    {
        Assert.True(IranianIds.IsValidLegalNationalId("10101589538"));
        Assert.False(IranianIds.IsValidLegalNationalId("10101589539"));
        Assert.False(IranianIds.IsValidLegalNationalId("1010158953"));
    }
}

public class CardSerialTests
{
    [Fact]
    public void Generated_serials_are_16_digits_luhn_valid_and_unique()
    {
        var set = new HashSet<string>();
        for (var i = 0; i < 20_000; i++)
        {
            var s = CardSerial.Generate();
            Assert.Equal(16, s.Length);
            Assert.True(s.All(char.IsAsciiDigit));
            Assert.NotEqual('0', s[0]);
            Assert.True(CardSerial.IsValid(s));
            Assert.True(set.Add(s));
        }
    }

    [Fact]
    public void Single_digit_typo_is_detected()
    {
        var s = CardSerial.Generate();
        var chars = s.ToCharArray();
        chars[5] = chars[5] == '9' ? '0' : (char)(chars[5] + 1);
        Assert.False(CardSerial.IsValid(new string(chars)));
    }

    [Fact]
    public void Serials_are_not_sequential()
    {
        var a = long.Parse(CardSerial.Generate()[..15]);
        var b = long.Parse(CardSerial.Generate()[..15]);
        Assert.True(Math.Abs(a - b) > 1000);
    }

    [Fact]
    public void Mask_shows_first_and_last_four() => Assert.Equal("1234 •••• •••• 3456", CardSerial.Mask("1234567890123456"));
}

public class CardLifecycleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static Card NewCard() => Card.Create(CardSerial.Generate(), DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1), null);

    [Theory]
    [InlineData(CardStatus.Created, CardStatus.Active, true)]
    [InlineData(CardStatus.Created, CardStatus.Cancelled, true)]
    [InlineData(CardStatus.Created, CardStatus.Suspended, false)]
    [InlineData(CardStatus.Created, CardStatus.Expired, false)]
    [InlineData(CardStatus.Active, CardStatus.Suspended, true)]
    [InlineData(CardStatus.Active, CardStatus.Created, false)]
    [InlineData(CardStatus.Suspended, CardStatus.Active, true)]
    [InlineData(CardStatus.Expired, CardStatus.Active, false)]
    [InlineData(CardStatus.Cancelled, CardStatus.Active, false)]
    [InlineData(CardStatus.Cancelled, CardStatus.Suspended, false)]
    public void Transition_table(CardStatus from, CardStatus to, bool allowed) => Assert.Equal(allowed, CardStatusRules.CanTransition(from, to));

    [Fact]
    public void Cannot_activate_without_holder()
    {
        var card = NewCard();
        var ex = Assert.Throws<DomainException>(() => card.ChangeStatus(CardStatus.Active, Now));
        Assert.Equal(DomainErrors.CardRequiresHolder, ex.Code);
    }

    [Fact]
    public void Full_lifecycle()
    {
        var card = NewCard();
        var company = Guid.NewGuid(); var user = Guid.NewGuid();
        card.AssignToUser(company, user);
        card.ChangeStatus(CardStatus.Active, Now);
        Assert.NotNull(card.ActivatedAt);
        card.ChangeStatus(CardStatus.Suspended, Now);
        card.UnassignUser();
        Assert.Null(card.AssignedUserId);
        Assert.Equal(company, card.CompanyId);
        card.ChangeStatus(CardStatus.Cancelled, Now);
        Assert.Throws<DomainException>(() => card.AssignToUser(company, user));
    }

    [Fact]
    public void Active_card_must_be_suspended_before_unassign()
    {
        var card = NewCard();
        card.AssignToUser(Guid.NewGuid(), Guid.NewGuid());
        card.ChangeStatus(CardStatus.Active, Now);
        Assert.Equal(DomainErrors.CardNotUnassignable, Assert.Throws<DomainException>(card.UnassignUser).Code);
    }

    [Fact]
    public void Cannot_reassign_to_another_user_or_company()
    {
        var card = NewCard();
        var company = Guid.NewGuid();
        card.AssignToUser(company, Guid.NewGuid());
        Assert.Equal(DomainErrors.CardAlreadyAssigned, Assert.Throws<DomainException>(() => card.AssignToUser(company, Guid.NewGuid())).Code);
        Assert.Equal(DomainErrors.CardAlreadyAssigned, Assert.Throws<DomainException>(() => card.AssignToUser(Guid.NewGuid(), card.AssignedUserId!.Value)).Code);
    }

    [Fact]
    public void Expired_date_blocks_activation()
    {
        var card = Card.Create(CardSerial.Generate(), DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), null);
        card.AssignToUser(Guid.NewGuid(), Guid.NewGuid());
        Assert.Throws<DomainException>(() => card.ChangeStatus(CardStatus.Active, Now));
    }
}

public class MembershipTests
{
    [Fact]
    public void Effective_only_when_active_and_in_window()
    {
        var today = new DateOnly(2026, 6, 1);
        var m = CompanyMembership.Create(Guid.NewGuid(), Guid.NewGuid(), 1, today.AddDays(-10));
        Assert.True(m.IsEffective(today));
        Assert.False(m.IsEffective(today.AddDays(-11)));
        m.Update(1, null, null, today.AddDays(-1));
        Assert.False(m.IsEffective(today));
        m.Update(1, null, null, null);
        m.Deactivate(today);
        Assert.False(m.IsEffective(today));
        m.Reactivate();
        Assert.True(m.IsEffective(today));
    }
}

public class CompanyRulesTests
{
    [Fact]
    public void Individual_requires_10_digit_national_code_and_drops_registration()
    {
        var c = Company.Create(CompanyType.Individual, "فروشگاه", "0499370899", "123", "09121112233", null);
        Assert.Null(c.RegistrationNumber);
        Assert.Throws<DomainException>(() => Company.Create(CompanyType.Individual, "x", "10101589538", null, "09121112233", null));
    }

    [Fact]
    public void Legal_requires_11_digit_id()
    {
        var c = Company.Create(CompanyType.Legal, "شرکت", "10101589538", "4455", "09121112233", null);
        Assert.Equal("4455", c.RegistrationNumber);
        Assert.Throws<DomainException>(() => Company.Create(CompanyType.Legal, "x", "0499370899", "1", "09121112233", null));
    }
}
