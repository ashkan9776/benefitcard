namespace BenefitCard.Domain.ValueObjects;

/// <summary>Checksum validation for Iranian identifiers.</summary>
public static class IranianIds
{
    /// <summary>کد ملی (individuals): 10 digits with mod-11 check digit.</summary>
    public static bool IsValidNationalCode(string? value)
    {
        if (value is null) return false;
        value = MobileNumber.ToAsciiDigits(value.Trim());
        if (value.Length != 10 || !value.All(char.IsAsciiDigit)) return false;
        if (value.Distinct().Count() == 1) return false;

        var sum = 0;
        for (var i = 0; i < 9; i++) sum += (value[i] - '0') * (10 - i);
        var r = sum % 11;
        var check = value[9] - '0';
        return r < 2 ? check == r : check == 11 - r;
    }

    /// <summary>شناسه ملی (legal entities): 11 digits with weighted mod-11 check digit.</summary>
    public static bool IsValidLegalNationalId(string? value)
    {
        if (value is null) return false;
        value = MobileNumber.ToAsciiDigits(value.Trim());
        if (value.Length != 11 || !value.All(char.IsAsciiDigit)) return false;
        if (value.Distinct().Count() == 1) return false;

        int[] coefficients = [29, 27, 23, 19, 17, 29, 27, 23, 19, 17];
        var d = (value[9] - '0') + 2;
        var sum = 0;
        for (var i = 0; i < 10; i++) sum += ((value[i] - '0') + d) * coefficients[i];
        var r = sum % 11;
        if (r == 10) r = 0;
        return r == value[10] - '0';
    }
}
