namespace BenefitCard.Application.Interfaces;

/// <summary>
/// The authenticated caller, resolved server-side on every request from the session in the database.
/// CompanyId is only non-null when the session's selected company has an ACTIVE, effective membership
/// in an ACTIVE company. Nothing in here comes from client-supplied values.
/// </summary>
public interface IRequestContext
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    Guid? SessionId { get; }
    Guid? CompanyId { get; }
    Guid? MembershipId { get; }
    string? CompanyRoleCode { get; }
    bool IsSystemAdmin { get; }
    IReadOnlySet<string> Permissions { get; }
    IReadOnlyList<string> SystemRoles { get; }
    string? IpAddress { get; }
    string? UserAgent { get; }
    string? RequestId { get; }

    bool HasPermission(string permission);
}

public static class RequestContextExtensions
{
    public static Guid RequireUserId(this IRequestContext ctx) =>
        ctx.UserId ?? throw new Common.UnauthorizedAppException();

    public static Guid RequireCompanyId(this IRequestContext ctx) =>
        ctx.CompanyId ?? throw new Common.ForbiddenException("ابتدا شرکت مورد نظر را انتخاب کنید.");
}

public enum DataScopeMode { None = 0, System = 1, Company = 2, Personal = 3 }

/// <summary>
/// Drives EF global query filters. Defaults to None (no tenant rows visible). The API sets it per area:
/// /admin → System, /company → Company(current company), /me → Personal(current user). Jobs set System explicitly.
/// </summary>
public interface IDataScope
{
    DataScopeMode Mode { get; }
    Guid? CompanyId { get; }
    Guid? UserId { get; }
    void UseSystem();
    void UseCompany(Guid companyId);
    void UsePersonal(Guid userId);
}
