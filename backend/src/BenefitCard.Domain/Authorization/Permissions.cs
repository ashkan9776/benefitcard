namespace BenefitCard.Domain.Authorization;

/// <summary>
/// Permission codes. System permissions are granted only by system roles; company.* permissions only
/// through an active company membership; me.* permissions are baseline for every authenticated active user
/// (the data behind them is always restricted to the caller).
/// </summary>
public static class Permissions
{
    // ---- System scope ----
    public const string CompaniesRead = "companies.read";
    public const string CompaniesCreate = "companies.create";
    public const string CompaniesUpdate = "companies.update";
    public const string UsersRead = "users.read";
    public const string UsersCreate = "users.create";
    public const string UsersUpdate = "users.update";
    public const string UsersImport = "users.import";
    public const string MembershipsManage = "memberships.manage";
    public const string RolesAssign = "roles.assign";
    public const string CardsRead = "cards.read";
    public const string CardsCreate = "cards.create";
    public const string CardsAssign = "cards.assign";
    public const string CardsStatusUpdate = "cards.status.update";
    public const string TransactionsRead = "transactions.read";
    public const string ReportsRead = "reports.read";
    public const string ReportsExport = "reports.export";
    public const string SmsSend = "sms.send";
    public const string SmsRead = "sms.read";
    public const string AuditRead = "audit.read";
    public const string SettingsManage = "settings.manage";
    public const string DashboardRead = "dashboard.read";

    // ---- Company scope ----
    public const string CompanyDashboardRead = "company.dashboard.read";
    public const string CompanyCardsRead = "company.cards.read";
    public const string CompanyMembersRead = "company.members.read";
    public const string CompanyTransactionsRead = "company.transactions.read";
    public const string CompanyReportsRead = "company.reports.read";
    public const string CompanyReportsExport = "company.reports.export";
    /// <summary>Not granted by any default role — must be granted explicitly per membership.</summary>
    public const string CompanyMembersManage = "company.members.manage";

    // ---- Personal scope (baseline) ----
    public const string MeDashboardRead = "me.dashboard.read";
    public const string MeCardsRead = "me.cards.read";
    public const string MeTransactionsRead = "me.transactions.read";
    public const string MeProfileUpdate = "me.profile.update";

    public static readonly string[] System =
    [
        CompaniesRead, CompaniesCreate, CompaniesUpdate, UsersRead, UsersCreate, UsersUpdate, UsersImport,
        MembershipsManage, RolesAssign, CardsRead, CardsCreate, CardsAssign, CardsStatusUpdate, TransactionsRead,
        ReportsRead, ReportsExport, SmsSend, SmsRead, AuditRead, SettingsManage, DashboardRead,
    ];

    public static readonly string[] Company =
    [
        CompanyDashboardRead, CompanyCardsRead, CompanyMembersRead, CompanyTransactionsRead,
        CompanyReportsRead, CompanyReportsExport, CompanyMembersManage,
    ];

    public static readonly string[] PersonalBaseline = [MeDashboardRead, MeCardsRead, MeTransactionsRead, MeProfileUpdate];
}

public static class RoleCodes
{
    public const string SystemAdmin = "SYSTEM_ADMIN";
    public const string CompanyOwner = "COMPANY_OWNER";
    public const string CompanyManager = "COMPANY_MANAGER";
    public const string Employee = "EMPLOYEE";
}
