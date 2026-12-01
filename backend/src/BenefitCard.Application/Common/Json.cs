using System.Text.Json;
using System.Text.Json.Serialization;

namespace BenefitCard.Application.Common;

public static class AppJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, Options);
}

public static class RowVersions
{
    public static string Encode(byte[] v) => Convert.ToBase64String(v);

    public static byte[] Decode(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) throw new AppValidationException("rowVersion", "نسخه رکورد ارسال نشده است.");
        try { return Convert.FromBase64String(v); }
        catch (FormatException) { throw new AppValidationException("rowVersion", "نسخه رکورد نامعتبر است."); }
    }
}
