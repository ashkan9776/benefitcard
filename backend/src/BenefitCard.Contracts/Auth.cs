namespace BenefitCard.Contracts.Auth;

public sealed record RequestOtpRequest(string Mobile);
public sealed record RequestOtpResponse(string Message, int ExpiresInSeconds, int ResendAfterSeconds);
public sealed record VerifyOtpRequest(string Mobile, string Code);
public sealed record SelectContextRequest(Guid? CompanyId);

public sealed record CompanyContextDto(Guid CompanyId, string CompanyName, string RoleCode, string RoleName);

public sealed record CurrentUserDto(
    Guid Id,
    string Mobile,
    string FullName,
    string? NationalCode,
    string? Email,
    bool IsSystemAdmin,
    IReadOnlyList<string> SystemRoles,
    IReadOnlyList<string> Permissions,
    CompanyContextDto? CurrentCompany,
    IReadOnlyList<CompanyContextDto> AvailableCompanies,
    bool RequiresContextSelection,
    DateTimeOffset AccessTokenExpiresAt);
