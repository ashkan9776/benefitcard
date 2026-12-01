using BenefitCard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BenefitCard.Infrastructure.Persistence.Configurations;

internal sealed class UserConfig : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users", t => t.HasCheckConstraint("CK_Users_Mobile", "LEN([Mobile]) = 11 AND [Mobile] LIKE '09%'"));
        b.Property(x => x.Mobile).HasMaxLength(11).IsUnicode(false).IsRequired();
        b.HasIndex(x => x.Mobile).IsUnique();
        b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        b.Property(x => x.NationalCode).HasMaxLength(10).IsUnicode(false);
        b.HasIndex(x => x.NationalCode);
        b.Property(x => x.Email).HasMaxLength(200);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.IsActive, x.CreatedAt });
    }
}

internal sealed class RoleConfig : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.Property(x => x.Code).HasMaxLength(50).IsUnicode(false);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.Scope).HasConversion<byte>();
    }
}

internal sealed class PermissionConfig : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> b)
    {
        b.Property(x => x.Code).HasMaxLength(80).IsUnicode(false);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Description).HasMaxLength(300);
        b.Property(x => x.Scope).HasConversion<byte>();
    }
}

internal sealed class RolePermissionConfig : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.HasKey(x => new { x.RoleId, x.PermissionId });
        b.HasOne(x => x.Role).WithMany(r => r.Permissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UserSystemRoleConfig : IEntityTypeConfiguration<UserSystemRole>
{
    public void Configure(EntityTypeBuilder<UserSystemRole> b)
    {
        b.HasKey(x => new { x.UserId, x.RoleId });
        b.HasOne(x => x.User).WithMany(u => u.SystemRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OtpRequestConfig : IEntityTypeConfiguration<OtpRequest>
{
    public void Configure(EntityTypeBuilder<OtpRequest> b)
    {
        b.Property(x => x.Mobile).HasMaxLength(11).IsUnicode(false);
        b.Property(x => x.CodeHash).HasMaxLength(128).IsUnicode(false);
        b.Property(x => x.IpAddress).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.Purpose).HasConversion<byte>();
        b.HasIndex(x => new { x.Mobile, x.CreatedAt });
        b.HasIndex(x => new { x.IpAddress, x.CreatedAt });
    }
}

internal sealed class UserSessionConfig : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Company>().WithMany().HasForeignKey(x => x.SelectedCompanyId).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.IpAddress).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.DeviceInfo).HasMaxLength(300);
        b.Property(x => x.RevokedReason).HasMaxLength(50).IsUnicode(false);
        b.HasIndex(x => new { x.UserId, x.RevokedAt });
    }
}

internal sealed class RefreshTokenConfig : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.HasOne(x => x.Session).WithMany(s => s.RefreshTokens).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.Property(x => x.TokenHash).HasMaxLength(128).IsUnicode(false);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.UserId);
        b.Property(x => x.DeviceInfo).HasMaxLength(300);
        b.Property(x => x.IpAddress).HasMaxLength(64).IsUnicode(false);
    }
}

internal sealed class CompanyConfig : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> b)
    {
        b.ToTable("Companies", t =>
        {
            t.HasCheckConstraint("CK_Companies_NationalId", "([CompanyType] = 1 AND LEN([NationalId]) = 10) OR ([CompanyType] = 2 AND LEN([NationalId]) = 11)");
            t.HasCheckConstraint("CK_Companies_Registration", "[CompanyType] = 2 OR [RegistrationNumber] IS NULL");
        });
        b.Property(x => x.CompanyType).HasConversion<byte>();
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.NationalId).HasMaxLength(11).IsUnicode(false).IsRequired();
        b.HasIndex(x => x.NationalId).IsUnique();
        b.Property(x => x.RegistrationNumber).HasMaxLength(30);
        b.Property(x => x.Mobile).HasMaxLength(11).IsUnicode(false);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Name);
    }
}

internal sealed class MembershipConfig : IEntityTypeConfiguration<CompanyMembership>
{
    public void Configure(EntityTypeBuilder<CompanyMembership> b)
    {
        b.ToTable("CompanyMemberships", t => t.HasCheckConstraint("CK_Memberships_Dates", "[EndDate] IS NULL OR [EndDate] >= [StartDate]"));
        b.HasOne(x => x.User).WithMany(u => u.Memberships).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Company).WithMany(c => c.Memberships).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        // At most one ACTIVE membership per (user, company); history rows may repeat.
        b.HasIndex(x => new { x.UserId, x.CompanyId }).IsUnique().HasFilter("[IsActive] = 1").HasDatabaseName("UX_Memberships_ActiveUserCompany");
        b.HasIndex(x => new { x.CompanyId, x.IsActive });
        b.Property(x => x.EmployeeCode).HasMaxLength(50);
        b.Property(x => x.JobTitle).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasMany(x => x.PermissionGrants).WithOne().HasForeignKey(g => g.MembershipId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class GrantConfig : IEntityTypeConfiguration<MembershipPermissionGrant>
{
    public void Configure(EntityTypeBuilder<MembershipPermissionGrant> b)
    {
        b.HasKey(x => new { x.MembershipId, x.PermissionId });
        b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CardConfig : IEntityTypeConfiguration<Card>
{
    public void Configure(EntityTypeBuilder<Card> b)
    {
        b.ToTable("BenefitCards", t =>
        {
            t.HasCheckConstraint("CK_Cards_Serial", "LEN([SerialNumber]) = 16");
            // A holder implies a company.
            t.HasCheckConstraint("CK_Cards_HolderNeedsCompany", "[AssignedUserId] IS NULL OR [CompanyId] IS NOT NULL");
            // Active cards always have a holder.
            t.HasCheckConstraint("CK_Cards_ActiveHasHolder", "[Status] <> 2 OR [AssignedUserId] IS NOT NULL");
        });
        b.Property(x => x.SerialNumber).HasMaxLength(16).IsUnicode(false).IsFixedLength();
        b.HasIndex(x => x.SerialNumber).IsUnique();
        b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.CardNumberMasked).HasMaxLength(25).IsUnicode(false);
        b.Property(x => x.CardNumberHash).HasMaxLength(128).IsUnicode(false);
        b.HasIndex(x => x.CardNumberHash).IsUnique().HasFilter("[CardNumberHash] IS NOT NULL");
        b.Property(x => x.Label).HasMaxLength(100);
        b.Property(x => x.Balance).HasPrecision(18, 2);
        b.Property(x => x.BalanceSource).HasMaxLength(50);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AssignedUser).WithMany().HasForeignKey(x => x.AssignedUserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CardBatch>().WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CompanyId, x.Status });
        b.HasIndex(x => new { x.AssignedUserId, x.Status });
        b.HasIndex(x => new { x.Status, x.ExpirationDate });
        b.HasIndex(x => x.CreatedAt);
    }
}

internal sealed class CardBatchConfig : IEntityTypeConfiguration<CardBatch>
{
    public void Configure(EntityTypeBuilder<CardBatch> b)
    {
        b.Property(x => x.IdempotencyKey).HasMaxLength(120).IsUnicode(false);
        b.HasIndex(x => x.IdempotencyKey).IsUnique();
        b.Property(x => x.RequestFingerprint).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.Label).HasMaxLength(100);
        b.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssignmentHistoryConfig : IEntityTypeConfiguration<CardAssignmentHistory>
{
    public void Configure(EntityTypeBuilder<CardAssignmentHistory> b)
    {
        b.ToTable("CardAssignmentHistory");
        b.Property(x => x.Action).HasConversion<byte>();
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasOne<Card>().WithMany().HasForeignKey(x => x.CardId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.CardId, x.CreatedAt });
        b.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
    }
}

internal sealed class TransactionConfig : IEntityTypeConfiguration<CardTransaction>
{
    public void Configure(EntityTypeBuilder<CardTransaction> b)
    {
        // HasTrigger: tells EF not to use OUTPUT clauses (incompatible with triggers) — see AppendOnlyTriggers migration.
        b.ToTable("CardTransactions", t => t.HasTrigger("TR_CardTransactions_Immutable"));
        b.HasOne(x => x.Card).WithMany().HasForeignKey(x => x.BenefitCardId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CardTransaction>().WithMany().HasForeignKey(x => x.CorrectsTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.TransactionType).HasConversion<byte>();
        b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.CardSerialMasked).HasMaxLength(25);
        b.Property(x => x.MerchantName).HasMaxLength(200);
        b.Property(x => x.ReferenceNumber).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.Source).HasMaxLength(50).IsUnicode(false);
        // Idempotent ingestion from each source.
        b.HasIndex(x => new { x.Source, x.ReferenceNumber }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.TransactionDate });
        b.HasIndex(x => new { x.UserId, x.TransactionDate });
        b.HasIndex(x => new { x.BenefitCardId, x.TransactionDate });
        b.HasIndex(x => x.TransactionDate);
    }
}

internal sealed class AuditLogConfig : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs", t => t.HasTrigger("TR_AuditLogs_AppendOnly"));
        b.Property(x => x.Action).HasMaxLength(100).IsUnicode(false);
        b.Property(x => x.EntityType).HasMaxLength(60).IsUnicode(false);
        b.Property(x => x.EntityId).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.RequestId).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.IpAddress).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.UserAgent).HasMaxLength(300);
        b.Property(x => x.Details).HasMaxLength(1000);
        b.Property(x => x.Result).HasConversion<byte>();
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => new { x.ActorUserId, x.CreatedAt });
        b.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        b.HasIndex(x => new { x.EntityType, x.EntityId });
        b.HasIndex(x => new { x.Action, x.CreatedAt });
    }
}

internal sealed class SmsMessageConfig : IEntityTypeConfiguration<SmsMessage>
{
    public void Configure(EntityTypeBuilder<SmsMessage> b)
    {
        b.Property(x => x.Mobile).HasMaxLength(11).IsUnicode(false);
        b.Property(x => x.Body).HasMaxLength(1000);
        b.Property(x => x.TemplateCode).HasMaxLength(50).IsUnicode(false);
        b.Property(x => x.Provider).HasMaxLength(50).IsUnicode(false);
        b.Property(x => x.ProviderMessageId).HasMaxLength(100).IsUnicode(false);
        b.Property(x => x.LastError).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.Category).HasConversion<byte>();
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasIndex(x => x.BatchId);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => new { x.Provider, x.ProviderMessageId });
    }
}

internal sealed class TemplateConfig : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> b)
    {
        b.Property(x => x.Code).HasMaxLength(50).IsUnicode(false);
        b.HasIndex(x => x.Code).IsUnique();
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Body).HasMaxLength(700);
        b.Property(x => x.Category).HasConversion<byte>();
    }
}

internal sealed class ImportJobConfig : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> b)
    {
        b.Property(x => x.Type).HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.FileName).HasMaxLength(255);
        b.Property(x => x.FileHash).HasMaxLength(64).IsUnicode(false);
        b.Property(x => x.Status).HasConversion<byte>();
        b.Property(x => x.Error).HasMaxLength(500);
        b.HasIndex(x => x.FileHash);
        b.HasIndex(x => x.CreatedAt);
        b.HasMany(x => x.Rows).WithOne().HasForeignKey(r => r.ImportJobId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ImportJobRowConfig : IEntityTypeConfiguration<ImportJobRow>
{
    public void Configure(EntityTypeBuilder<ImportJobRow> b)
    {
        b.Property(x => x.Mobile).HasMaxLength(30);
        b.Property(x => x.FullName).HasMaxLength(150);
        b.Property(x => x.NationalCode).HasMaxLength(20);
        b.Property(x => x.EmployeeCode).HasMaxLength(50);
        b.Property(x => x.Error).HasMaxLength(300);
        b.Property(x => x.Status).HasConversion<byte>();
        b.HasIndex(x => new { x.ImportJobId, x.Status, x.RowNumber });
    }
}

internal sealed class SystemSettingConfig : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> b)
    {
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(100).IsUnicode(false);
        b.Property(x => x.Value).HasMaxLength(1000);
    }
}
