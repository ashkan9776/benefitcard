namespace BenefitCard.Contracts.Settings;

public sealed record SettingDto(string Key, string Value, string Type, string Group, string Label, string Description);
public sealed record UpdateSettingsRequest(IReadOnlyDictionary<string, string> Values);

public sealed record ProfileDto(Guid Id, string Mobile, string FullName, string? NationalCode, string? Email, DateTimeOffset CreatedAt);
public sealed record UpdateProfileRequest(string FullName, string? Email);
