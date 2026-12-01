using BenefitCard.Domain.Common;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.Exceptions;
using BenefitCard.Domain.ValueObjects;

namespace BenefitCard.Domain.Entities;

public class Company : Entity, IHasTimestamps, IHasRowVersion
{
    private Company() { }

    public CompanyType CompanyType { get; private set; }
    public string Name { get; private set; } = null!;
    /// <summary>Individual: 10-digit national code. Legal: 11-digit national ID.</summary>
    public string NationalId { get; private set; } = null!;
    /// <summary>Required for legal entities, not applicable to individuals.</summary>
    public string? RegistrationNumber { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public User? Owner { get; private set; }
    public string Mobile { get; private set; } = null!;
    public string? Address { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<CompanyMembership> Memberships { get; private set; } = new List<CompanyMembership>();

    public static Company Create(CompanyType type, string name, string nationalId, string? registrationNumber, string mobile, string? address)
    {
        var c = new Company();
        c.Update(type, name, nationalId, registrationNumber, mobile, address);
        return c;
    }

    public void Update(CompanyType type, string name, string nationalId, string? registrationNumber, string mobile, string? address)
    {
        nationalId = MobileNumber.ToAsciiDigits(nationalId.Trim());
        var valid = type == CompanyType.Individual ? IranianIds.IsValidNationalCode(nationalId) : IranianIds.IsValidLegalNationalId(nationalId);
        if (!valid) throw new DomainException(DomainErrors.InvalidNationalId, "شناسه/کد ملی نامعتبر است.");

        CompanyType = type;
        Name = name.Trim();
        NationalId = nationalId;
        RegistrationNumber = type == CompanyType.Legal && !string.IsNullOrWhiteSpace(registrationNumber) ? registrationNumber.Trim() : null;
        Mobile = MobileNumber.Normalize(mobile);
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
    }

    public void SetOwner(Guid userId) => OwnerUserId = userId;
    public void SetActive(bool active) => IsActive = active;
}

/// <summary>
/// A user's role inside one company. Authorization for company resources always goes through
/// an ACTIVE membership; a user may hold memberships in several companies with different roles.
/// At most one active membership per (user, company) — enforced by a filtered unique index.
/// </summary>
public class CompanyMembership : Entity, IHasTimestamps, IHasRowVersion
{
    private CompanyMembership() { }

    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public Guid CompanyId { get; private set; }
    public Company Company { get; private set; } = null!;
    public int RoleId { get; private set; }
    public Role Role { get; private set; } = null!;
    public bool IsActive { get; private set; } = true;
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public string? EmployeeCode { get; private set; }
    public string? JobTitle { get; private set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];

    /// <summary>Extra permissions granted explicitly to this membership on top of the role's defaults.</summary>
    public ICollection<MembershipPermissionGrant> PermissionGrants { get; private set; } = new List<MembershipPermissionGrant>();

    public static CompanyMembership Create(Guid userId, Guid companyId, int roleId, DateOnly startDate, string? employeeCode = null, string? jobTitle = null) => new()
    {
        UserId = userId,
        CompanyId = companyId,
        RoleId = roleId,
        StartDate = startDate,
        EmployeeCode = Clean(employeeCode),
        JobTitle = Clean(jobTitle),
    };

    public void Update(int roleId, string? employeeCode, string? jobTitle, DateOnly? endDate)
    {
        RoleId = roleId;
        EmployeeCode = Clean(employeeCode);
        JobTitle = Clean(jobTitle);
        EndDate = endDate;
    }

    public void Deactivate(DateOnly today) { IsActive = false; EndDate ??= today; }
    public void Reactivate() { IsActive = true; EndDate = null; }

    /// <summary>Active flag AND within the validity window.</summary>
    public bool IsEffective(DateOnly today) => IsActive && StartDate <= today && (EndDate is null || EndDate >= today);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

public class MembershipPermissionGrant
{
    public Guid MembershipId { get; set; }
    public int PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
    public DateTimeOffset GrantedAt { get; set; }
    public Guid? GrantedByUserId { get; set; }
}
