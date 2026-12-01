using System.Security.Cryptography;

namespace BenefitCard.Domain.ValueObjects;

/// <summary>
/// 16-digit INTERNAL card serial number. This is NOT a payment card number (PAN):
/// 15 cryptographically random digits (first digit non-zero) followed by a Luhn check digit,
/// so mistyped serials can be rejected client-side without a database round trip.
/// Randomness makes serials non-enumerable (~9e14 space).
/// </summary>
public static class CardSerial
{
    public const int Length = 16;

    public static string Generate()
    {
        Span<char> digits = stackalloc char[Length];
        digits[0] = (char)('1' + RandomNumberGenerator.GetInt32(0, 9));
        for (var i = 1; i < Length - 1; i++) digits[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
        digits[Length - 1] = LuhnCheckDigit(digits[..(Length - 1)]);
        return new string(digits);
    }

    public static bool IsValid(string? serial) =>
        serial is { Length: Length } && serial.All(char.IsAsciiDigit) && LuhnCheckDigit(serial.AsSpan(0, Length - 1)) == serial[^1];

    /// <summary>"1234 •••• •••• 5678"</summary>
    public static string Mask(string serial) =>
        serial.Length == Length ? $"{serial[..4]} •••• •••• {serial[^4..]}" : "••••";

    public static string Format(string serial) =>
        serial.Length == Length ? $"{serial[..4]} {serial[4..8]} {serial[8..12]} {serial[12..]}" : serial;

    private static char LuhnCheckDigit(ReadOnlySpan<char> payload)
    {
        var sum = 0;
        var doubleIt = true; // rightmost payload digit is doubled because the check digit follows it
        for (var i = payload.Length - 1; i >= 0; i--)
        {
            var d = payload[i] - '0';
            if (doubleIt) { d *= 2; if (d > 9) d -= 9; }
            sum += d;
            doubleIt = !doubleIt;
        }
        return (char)('0' + (10 - sum % 10) % 10);
    }
}
