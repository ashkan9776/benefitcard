using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Memberships;
using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Users;

public class UserListQuery : PageQuery
{
    public bool? IsActive { get; set; }
    public Guid? CompanyId { get; set; }
    public bool? IsSystemAdmin { get; set; }
}

public sealed record UserListItemDto(
    Guid Id, string Mobile, string FullName, string? NationalCode, bool IsActive, bool IsSystemAdmin,
    int MembershipCount, int CardCount, DateTimeOffset? LastLoginAt, DateTimeOffset CreatedAt);

public sealed record UserDetailDto(
    Guid Id, string Mobile, string FullName, string? NationalCode, string? Email, bool IsActive,
    IReadOnlyList<string> SystemRoles, IReadOnlyList<MembershipDto> Memberships, IReadOnlyList<CardListItemDto> Cards,
    DateTimeOffset? LastLoginAt, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, string RowVersion);

public sealed record CreateUserRequest(string Mobile, string FullName, string? NationalCode, string? Email);
public sealed record UpdateUserRequest(string Mobile, string FullName, string? NationalCode, string? Email, string RowVersion);
public sealed record SetSystemRolesRequest(IReadOnlyList<string> RoleCodes);

public sealed record ImportJobDto(
    Guid Id, string FileName, ImportJobStatus Status, Guid? CompanyId, string? CompanyName, string? RoleCode,
    int TotalRows, int ValidRows, int InvalidRows, int SuccessCount, int FailedCount, int SkippedCount,
    string? Error, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt,
    IReadOnlyList<ImportRowDto> PreviewRows);

public sealed record ImportRowDto(int Row, string? Mobile, string? FullName, string? NationalCode, string? EmployeeCode, ImportRowStatus Status, string? Reason);

public sealed record ImportResultSummary(int TotalRows, int SuccessCount, int FailedCount, IReadOnlyList<ImportRowError> Errors);
public sealed record ImportRowError(int Row, string Reason);
