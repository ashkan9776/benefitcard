namespace BenefitCard.Contracts.Memberships;

public class MemberListQuery : PageQuery
{
    public bool? IsActive { get; set; }
    public string? RoleCode { get; set; }
}

public sealed record MembershipDto(
    Guid Id, Guid UserId, string UserFullName, string UserMobile, bool UserIsActive,
    Guid CompanyId, string CompanyName, string RoleCode, string RoleName,
    bool IsActive, DateOnly StartDate, DateOnly? EndDate, string? EmployeeCode, string? JobTitle,
    IReadOnlyList<string> ExtraPermissions, int CardCount, DateTimeOffset CreatedAt, string RowVersion);

/// <summary>Either UserId (existing user) or Mobile + FullName (find-or-create by normalized mobile).</summary>
public sealed record AddMemberRequest(
    Guid? UserId, string? Mobile, string? FullName, string? NationalCode,
    string RoleCode, DateOnly? StartDate, string? EmployeeCode, string? JobTitle, IReadOnlyList<string>? ExtraPermissions);

public sealed record UpdateMemberRequest(
    string RoleCode, string? EmployeeCode, string? JobTitle, DateOnly? EndDate,
    IReadOnlyList<string>? ExtraPermissions, string RowVersion);
