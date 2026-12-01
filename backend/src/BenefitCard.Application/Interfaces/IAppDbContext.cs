using BenefitCard.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Application.Interfaces;

/// <summary>
/// Persistence port. Tenant-owned sets (Cards, CardTransactions, CompanyMemberships, CardAssignmentHistory,
/// Users, Companies) carry global query filters driven by <see cref="IDataScope"/>; the default scope denies all rows.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserSystemRole> UserSystemRoles { get; }
    DbSet<OtpRequest> OtpRequests { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Company> Companies { get; }
    DbSet<CompanyMembership> CompanyMemberships { get; }
    DbSet<MembershipPermissionGrant> MembershipPermissionGrants { get; }
    DbSet<Card> Cards { get; }
    DbSet<CardBatch> CardBatches { get; }
    DbSet<CardAssignmentHistory> CardAssignmentHistory { get; }
    DbSet<CardTransaction> CardTransactions { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SmsMessage> SmsMessages { get; }
    DbSet<NotificationTemplate> NotificationTemplates { get; }
    DbSet<ImportJob> ImportJobs { get; }
    DbSet<ImportJobRow> ImportJobRows { get; }
    DbSet<SystemSetting> SystemSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Runs work in a serializable-enough (read committed + rowversion) transaction, retry-safe with the execution strategy.</summary>
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct = default);

    bool IsUniqueViolation(Exception ex);
    bool IsConcurrencyConflict(Exception ex);

    /// <summary>Sets the original rowversion for optimistic concurrency checks on update.</summary>
    void SetOriginalRowVersion(object entity, byte[] rowVersion);
}
