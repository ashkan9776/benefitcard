# Entity Relationship Diagram

```mermaid
erDiagram
    Users ||--o{ CompanyMemberships : "has"
    Companies ||--o{ CompanyMemberships : "has"
    Roles ||--o{ CompanyMemberships : "role (Company scope)"
    Roles ||--o{ RolePermissions : ""
    Permissions ||--o{ RolePermissions : ""
    CompanyMemberships ||--o{ MembershipPermissionGrants : "extra grants"
    Permissions ||--o{ MembershipPermissionGrants : ""
    Users ||--o{ UserSystemRoles : "system roles"
    Roles ||--o{ UserSystemRoles : "role (System scope)"
    Users ||--o| Companies : "owner (OwnerUserId)"
    Users ||--o{ UserSessions : ""
    UserSessions ||--o{ RefreshTokens : "rotation chain"
    Companies ||--o{ UserSessions : "selected context"
    CardBatches ||--o{ BenefitCards : "generated in"
    Companies ||--o{ BenefitCards : "allocated to"
    Users ||--o{ BenefitCards : "holder"
    BenefitCards ||--o{ CardAssignmentHistory : ""
    BenefitCards ||--o{ CardTransactions : ""
    Companies ||--o{ CardTransactions : "company at time of txn"
    Users ||--o{ CardTransactions : "holder at time of txn"
    CardTransactions ||--o{ CardTransactions : "CorrectsTransactionId"
    ImportJobs ||--o{ ImportJobRows : ""

    Users { uniqueidentifier Id PK  varchar11 Mobile UK  nvarchar FullName  varchar10 NationalCode  bit IsActive  rowversion RowVersion }
    Companies { uniqueidentifier Id PK  tinyint CompanyType  nvarchar Name  varchar11 NationalId UK  nvarchar RegistrationNumber  uniqueidentifier OwnerUserId FK  bit IsActive }
    CompanyMemberships { uniqueidentifier Id PK  uniqueidentifier UserId FK  uniqueidentifier CompanyId FK  int RoleId FK  bit IsActive  date StartDate  date EndDate }
    BenefitCards { uniqueidentifier Id PK  char16 SerialNumber UK  uniqueidentifier CompanyId FK  uniqueidentifier AssignedUserId FK  tinyint Status  date ExpirationDate  decimal Balance }
    CardTransactions { uniqueidentifier Id PK  uniqueidentifier BenefitCardId FK  decimal Amount  tinyint TransactionType  tinyint Status  varchar Source  varchar ReferenceNumber  bit IsSimulated }
    AuditLogs { bigint Id PK  uniqueidentifier ActorUserId  varchar Action  varchar EntityType  varchar EntityId  uniqueidentifier CompanyId  tinyint Result }
    OtpRequests { uniqueidentifier Id PK  varchar11 Mobile  varchar CodeHash  datetimeoffset ExpiresAt  int AttemptCount  datetimeoffset ConsumedAt }
```

Stand-alone tables (no FKs by design): `AuditLogs` (append-only; references are logical so history survives), `SmsMessages`, `NotificationTemplates`, `SystemSettings`, `OtpRequests`, `CardBatches` (FK to company/creator), Hangfire tables in schema `hangfire`.
