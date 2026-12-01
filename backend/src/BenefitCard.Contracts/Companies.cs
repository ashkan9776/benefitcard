using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Companies;

public class CompanyListQuery : PageQuery
{
    public CompanyType? CompanyType { get; set; }
    public bool? IsActive { get; set; }
}

public sealed record CompanyListItemDto(
    Guid Id, CompanyType CompanyType, string Name, string NationalId, string? RegistrationNumber,
    Guid? OwnerUserId, string? OwnerName, string? OwnerMobile, string Mobile,
    int CardCount, int MemberCount, bool IsActive, DateTimeOffset CreatedAt);

public sealed record CompanyDetailDto(
    Guid Id, CompanyType CompanyType, string Name, string NationalId, string? RegistrationNumber,
    Guid? OwnerUserId, string? OwnerName, string? OwnerMobile, string Mobile, string? Address,
    bool IsActive, int CardCount, int ActiveCardCount, int MemberCount, int ActiveMemberCount,
    DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, string RowVersion);

public sealed record CompanyOwnerInput(string Mobile, string FullName, string? NationalCode);

public sealed record CreateCompanyRequest(
    CompanyType CompanyType, string Name, string NationalId, string? RegistrationNumber,
    string Mobile, string? Address, CompanyOwnerInput Owner, string? OwnerRoleCode);

public sealed record UpdateCompanyRequest(
    CompanyType CompanyType, string Name, string NationalId, string? RegistrationNumber,
    string Mobile, string? Address, string RowVersion);
