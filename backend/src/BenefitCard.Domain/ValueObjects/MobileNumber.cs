using System.Text;

namespace BenefitCard.Domain.ValueObjects;

/// <summary>
/// Iranian mobile number normalization. Canonical form is 11 digits: 09XXXXXXXXX.
/// Accepts Persian/Arabic-Indic digits, spaces, dashes, +98 / 0098 / 98 prefixes.
/// </summary>
public static class MobileNumber
{
    public static bool TryNormalize(string? input, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            var digit = ToAsciiDigit(ch);
            if (digit is not null) sb.Append(digit.Value);
            else if (ch is ' ' or '-' or '(' or ')' or '‌') continue;
            else if (ch == '+' && sb.Length == 0) continue;
            else return false;
        }

        var s = sb.ToString();
        if (s.StartsWith("0098")) s = "0" + s[4..];
        else if (s.StartsWith("98") && s.Length == 12) s = "0" + s[2..];
        else if (s.StartsWith('9') && s.Length == 10) s = "0" + s;

        if (s.Length != 11 || !s.StartsWith("09")) return false;
        normalized = s;
        return true;
    }

    public static string Normalize(string input) =>
        TryNormalize(input, out var n)
            ? n
            : throw new Exceptions.DomainException(Exceptions.DomainErrors.InvalidMobile, "شماره موبایل نامعتبر است.");

    /// <summary>0912***6789 — for logs and audit records.</summary>
    public static string Mask(string normalized) =>
        normalized.Length == 11 ? $"{normalized[..4]}***{normalized[7..]}" : "***";

    internal static char? ToAsciiDigit(char ch) => ch switch
    {
        >= '0' and <= '9' => ch,
        >= '۰' and <= '۹' => (char)('0' + (ch - '۰')), // Persian
        >= '٠' and <= '٩' => (char)('0' + (ch - '٠')), // Arabic-Indic
        _ => null,
    };

    public static string ToAsciiDigits(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input) sb.Append(ToAsciiDigit(ch) ?? ch);
        return sb.ToString();
    }
}
