# Database Schema

SQL Server 2022, EF Core 10 migrations in `backend/src/BenefitCard.Infrastructure/Persistence/Migrations`:

| Migration | Content |
|---|---|
| `InitialCreate` | all tables, keys, FKs, indexes, check constraints |
| `AppendOnlyTriggers` | `INSTEAD OF UPDATE, DELETE` triggers on `AuditLogs` and `CardTransactions` |

Conventions: `uniqueidentifier` keys generated as Guid v7 in the application; `datetimeoffset` timestamps (`CreatedAt`, `UpdatedAt` maintained in `SaveChanges`); `date` for business dates; enums as `tinyint`; `rowversion` concurrency tokens on mutable aggregates; `Restrict` deletes everywhere business data hangs off a row (nothing is hard-deleted by the application except expired OTPs/sessions).

## Tables

| Table | Purpose | Keys / constraints / indexes |
|---|---|---|
| **Users** | people; login identifier = normalized mobile | UK `Mobile`; CK `LEN(Mobile)=11 AND Mobile LIKE '09%'`; IX `NationalCode`; IX `(IsActive, CreatedAt)`; rowversion |
| **Roles** | `SYSTEM_ADMIN` (System), `COMPANY_OWNER`, `COMPANY_MANAGER`, `EMPLOYEE` (Company) | UK `Code` |
| **Permissions** | 28 permission codes with scope | UK `Code` |
| **RolePermissions** | role → permission | PK `(RoleId, PermissionId)` |
| **UserSystemRoles** | system-level grants, independent of memberships | PK `(UserId, RoleId)` |
| **Companies** | individual or legal entity | UK `NationalId`; CK national-id length by type (10 / 11); CK registration number only for legal; FK `OwnerUserId`; IX `Name`; rowversion |
| **CompanyMemberships** | user ↔ company ↔ role, with validity window | **filtered UK `(UserId, CompanyId) WHERE IsActive = 1`**; CK `EndDate >= StartDate`; IX `(CompanyId, IsActive)`; rowversion |
| **MembershipPermissionGrants** | explicit extra company permissions | PK `(MembershipId, PermissionId)` |
| **OtpRequests** | hashed one-time codes | IX `(Mobile, CreatedAt)`, `(IpAddress, CreatedAt)` — feeds throttling |
| **UserSessions** | server-side session + selected company context | IX `(UserId, RevokedAt)` |
| **RefreshTokens** | SHA-256 of rotating refresh tokens | UK `TokenHash`; FK session (cascade) |
| **CardBatches** | one row per generation request | UK `IdempotencyKey`; `RequestFingerprint` (SHA-256 of parameters) |
| **BenefitCards** | cards | UK `SerialNumber` (char(16)); filtered UK `CardNumberHash`; CK serial length 16; **CK holder ⇒ company**; **CK Active ⇒ holder**; IX `(CompanyId, Status)`, `(AssignedUserId, Status)`, `(Status, ExpirationDate)`, `CreatedAt`; rowversion |
| **CardAssignmentHistory** | every assign/unassign | IX `(CardId, CreatedAt)`, `(CompanyId, CreatedAt)`, `(UserId, CreatedAt)` |
| **CardTransactions** | immutable ledger rows from providers | **UK `(Source, ReferenceNumber)`** (idempotent ingestion); IX by company/user/card + date; self-FK `CorrectsTransactionId`; **trigger: no UPDATE/DELETE** |
| **AuditLogs** | append-only audit trail | `bigint` identity; IX `CreatedAt`, `(ActorUserId, CreatedAt)`, `(CompanyId, CreatedAt)`, `(EntityType, EntityId)`, `(Action, CreatedAt)`; **trigger: no UPDATE/DELETE** |
| **SmsMessages** | outbound SMS + delivery state (OTP bodies redacted) | IX `(Status, CreatedAt)`, `BatchId`, `CreatedAt`, `(Provider, ProviderMessageId)` |
| **NotificationTemplates** | SMS templates (`{name} {company} {card} {expiry} {status} {signature}`) | UK `Code` |
| **ImportJobs / ImportJobRows** | Excel import jobs, per-row validation state | IX `FileHash`; IX `(ImportJobId, Status, RowNumber)` |
| **SystemSettings** | whitelisted non-secret settings | PK `Key` |
| `hangfire.*` | Hangfire job storage (created by Hangfire) | — |

## Money and precision

`decimal(18,2)` for `Balance` and `Amount` (Rial). `Balance` is **nullable**: `NULL` means "no balance source" and is never coerced to 0.

## Applying migrations

```bash
# development (also done automatically on API start when Database__MigrateOnStartup=true)
cd backend && dotnet tool restore && dotnet ef database update -p src/BenefitCard.Infrastructure -s src/BenefitCard.Api
# production / CI: the image's one-shot command
docker compose -f docker-compose.production.yml run --rm migrator     # = dotnet BenefitCard.Api.dll --migrate
```

New migration: `dotnet ef migrations add <Name> -p src/BenefitCard.Infrastructure -s src/BenefitCard.Api -o Persistence/Migrations`.
