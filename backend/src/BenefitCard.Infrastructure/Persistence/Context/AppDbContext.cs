using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Common;
using BenefitCard.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Infrastructure.Persistence.Context;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IDataScope scope, TimeProvider clock) : DbContext(options), IAppDbContext
{
    // Evaluated per query by EF (context-instance members are parameterized, not baked into the cached model).
    private DataScopeMode ScopeMode => scope.Mode;
    private Guid? ScopeCompanyId => scope.CompanyId;
    private Guid? ScopeUserId => scope.UserId;

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserSystemRole> UserSystemRoles => Set<UserSystemRole>();
    public DbSet<OtpRequest> OtpRequests => Set<OtpRequest>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyMembership> CompanyMemberships => Set<CompanyMembership>();
    public DbSet<MembershipPermissionGrant> MembershipPermissionGrants => Set<MembershipPermissionGrant>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<CardBatch> CardBatches => Set<CardBatch>();
    public DbSet<CardAssignmentHistory> CardAssignmentHistory => Set<CardAssignmentHistory>();
    public DbSet<CardTransaction> CardTransactions => Set<CardTransaction>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SmsMessage> SmsMessages => Set<SmsMessage>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
    public DbSet<ImportJobRow> ImportJobRows => Set<ImportJobRow>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // ---------------- Tenant isolation (defense in depth; explicit predicates exist in every service) ----------------
        // Default scope (None) matches nothing: a code path that forgets to establish a scope sees no tenant data.
        b.Entity<Card>().HasQueryFilter(c =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && c.CompanyId == ScopeCompanyId)
            || (ScopeMode == DataScopeMode.Personal && c.AssignedUserId == ScopeUserId));

        b.Entity<CardTransaction>().HasQueryFilter(t =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && t.CompanyId == ScopeCompanyId)
            || (ScopeMode == DataScopeMode.Personal && t.UserId == ScopeUserId));

        b.Entity<CardAssignmentHistory>().HasQueryFilter(h =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && h.CompanyId == ScopeCompanyId)
            || (ScopeMode == DataScopeMode.Personal && h.UserId == ScopeUserId));

        b.Entity<CompanyMembership>().HasQueryFilter(m =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && m.CompanyId == ScopeCompanyId)
            || (ScopeMode == DataScopeMode.Personal && m.UserId == ScopeUserId));

        b.Entity<Company>().HasQueryFilter(c =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && c.Id == ScopeCompanyId)
            || (ScopeMode == DataScopeMode.Personal && c.Memberships.Any(m => m.UserId == ScopeUserId)));

        b.Entity<User>().HasQueryFilter(u =>
            ScopeMode == DataScopeMode.System
            || (ScopeMode == DataScopeMode.Company && u.Memberships.Any(m => m.CompanyId == ScopeCompanyId))
            || (ScopeMode == DataScopeMode.Personal && u.Id == ScopeUserId));
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        foreach (var entry in ChangeTracker.Entries())
        {
            switch (entry.Entity)
            {
                case AuditLog when entry.State is EntityState.Modified or EntityState.Deleted:
                    throw new InvalidOperationException("Audit logs are append-only.");
                case AuditLog log when entry.State == EntityState.Added && log.CreatedAt == default:
                    log.CreatedAt = now;
                    break;
                case CardTransaction when entry.State is EntityState.Modified or EntityState.Deleted:
                    throw new InvalidOperationException("Card transactions are immutable; post an Adjustment instead.");
            }

            if (entry.Entity is IHasTimestamps ts)
            {
                if (entry.State == EntityState.Added && ts.CreatedAt == default) ts.CreatedAt = now;
                if (entry.State == EntityState.Modified) ts.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Added && entry.Metadata.FindProperty("CreatedAt") is { } p
                     && p.ClrType == typeof(DateTimeOffset) && (DateTimeOffset)entry.Property("CreatedAt").CurrentValue! == default)
            {
                entry.Property("CreatedAt").CurrentValue = now;
            }
        }
        return await base.SaveChangesAsync(cancellationToken);
    }

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct = default)
    {
        if (Database.CurrentTransaction is not null) return await work(ct);
        await using var tx = await Database.BeginTransactionAsync(ct);
        try
        {
            var result = await work(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            DiscardPendingChanges();
            throw;
        }
    }

    /// <summary>After a rolled-back unit of work, drop pending inserts and revert edits so a retry starts clean.</summary>
    private void DiscardPendingChanges()
    {
        foreach (var e in ChangeTracker.Entries().ToList())
        {
            switch (e.State)
            {
                case EntityState.Added: e.State = EntityState.Detached; break;
                case EntityState.Modified or EntityState.Deleted: e.CurrentValues.SetValues(e.OriginalValues); e.State = EntityState.Unchanged; break;
            }
        }
    }

    public bool IsUniqueViolation(Exception ex) =>
        ex is DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } };

    public bool IsConcurrencyConflict(Exception ex) => ex is DbUpdateConcurrencyException;

    public void SetOriginalRowVersion(object entity, byte[] rowVersion) =>
        Entry(entity).Property(nameof(IHasRowVersion.RowVersion)).OriginalValue = rowVersion;
}
