# Architecture

## Overview

```
Browser ──HTTPS──► Nginx ──/api/*──► BenefitCard.Api (ASP.NET Core, .NET 10) ──► SQL Server 2022
                     │                     │  └─ Hangfire server (jobs, same process, SQL storage)
                     └──/*──────► Next.js (standalone, SSR + client)
```

* **Modular monolith**, one deployable API + one web app. No microservices.
* **Same-origin**: Nginx serves the web app and proxies `/api`. Auth cookies are first-party and `SameSite=Strict`.
* Background jobs run inside the API process via Hangfire with SQL Server storage (persistent queue, retries). Tests and minimal setups use an inline scheduler.

## Backend — Clean Architecture

```
backend/
├── src/
│   ├── BenefitCard.Domain          entities + invariants (Card lifecycle, Company, Membership), value objects
│   │                               (MobileNumber, IranianIds, CardSerial), Permissions catalogue. No dependencies.
│   ├── BenefitCard.Contracts       request/response DTOs (references Domain only for shared enums)
│   ├── BenefitCard.Application     feature services (Features/<Module>), FluentValidation validators, ports
│   │                               (IAppDbContext, IRequestContext, IDataScope, ISmsProvider, ITransactionProvider,
│   │                               IBalanceProvider, ICardIssuerProvider, IReportRenderer, IUserImportReader,
│   │                               IBackgroundJobScheduler, IAuditLogger, ITokenService, ISecretHasher)
│   ├── BenefitCard.Infrastructure  EF Core (AppDbContext, configurations, migrations, seeders), JWT/HMAC,
│   │                               audit logger, SMS + integration adapters, ClosedXML/QuestPDF, Hangfire
│   └── BenefitCard.Api             thin controllers, middleware (errors, request id/security headers, CSRF),
│                                   authorization policies, area scope filter, validation filter, Program
└── tests/  UnitTests · IntegrationTests · SecurityTests · Shared (Testcontainers host)
```

Dependency direction: `Api → Infrastructure → Application → (Domain, Contracts)`.

### Deliberate simplifications

* **No MediatR / CQRS framework** (MediatR became commercially licensed; it added nothing here). Each module is a concrete service class (`CardService`, `CardQueries`, …) injected into controllers.
* **No repository layer**: services use `IAppDbContext` (EF `DbSet`s) directly. EF is already a unit of work + repository; tenant safety is provided by the scope mechanism below.
* Interfaces exist only for ports with (or expecting) multiple implementations or test substitution.

### Request pipeline

1. `ForwardedHeaders` (trusted proxy networks only) → `RequestContextMiddleware` (request id, IP, UA, security headers) → `ErrorHandlingMiddleware` → Serilog request logging
2. CORS (disabled unless origins configured) → rate limiter → **CSRF double-submit** → JWT authentication
3. `OnTokenValidated` → `PrincipalResolver` loads session, user status, system roles, and the selected company membership **from the database on every request**, filling the scoped `RequestContext`
4. Authorization: global "authenticated" filter + controller-level area policy + per-action `[HasPermission]`
5. `AreaScope` action filter sets the EF data scope (System / Company / Personal)
6. `ValidationFilter` runs FluentValidation for every argument
7. Controller → service → `IAppDbContext`

### Multi-tenancy (defence in depth)

| Layer | Mechanism |
|---|---|
| Identity | token carries only `sub` + `sid`; roles, permissions and company come from DB per request |
| Context | selected company lives on the server-side `UserSession`; validated against an *effective* membership in an *active* company on each request |
| Authorization | `SystemAccess` / `CompanyContext` policies + permission policies; default deny |
| Service | every company/personal query starts from `CardQueries.Scoped(area)` / `TransactionQueries.Scoped(area)` which add an explicit `CompanyId == ctx.CompanyId` / `UserId == ctx.UserId` predicate; client-supplied `companyId`/`userId` filters are ignored outside the admin area |
| Data | EF global query filters on `Card`, `CardTransaction`, `CardAssignmentHistory`, `CompanyMembership`, `Company`, `User` driven by `IDataScope`; **default scope `None` matches no rows** |
| Database | constraints (unique active membership, holder-needs-company, active-has-holder), append-only triggers |

### Background jobs

| Job | Trigger | Notes |
|---|---|---|
| `UserImportJob` | enqueued on import confirm | batches of 250, re-runnable |
| `SmsDispatchJob` | enqueued on bulk/notification; recurring retry sweep (5 min) | each message ≤3 attempts |
| `CardExpirationJob` | daily 23:30 UTC | Active/Suspended past expiry → Expired, audited |
| `ExpiryReminderJob` | daily | one SMS per card (`ExpiryNotifiedAt`) |
| `CardDataSyncJob` | every 15 min | no-op unless a transaction/balance provider is configured; dedupe on `(Source, ReferenceNumber)` |
| `SmsDeliveryStatusJob` | every 10 min | provider delivery reports |
| `HousekeepingJob` | daily | deletes old OTP rows and dead sessions; never audit data |

## Frontend

See FRONTEND_ARCHITECTURE.md and UI_DESIGN_SYSTEM.md.

## Key technology decisions

| Decision | Reason |
|---|---|
| .NET 10 LTS packages pinned (Central Package Management) | .NET 11 packages are not compatible with net10.0 |
| Guid v7 keys | non-enumerable ids in URLs, index-friendly ordering |
| `DateTimeOffset` timestamps, `DateOnly` business dates | unambiguous instants; Jalali conversion at the edges |
| QuestPDF + ClosedXML | RTL + Persian font in PDF, RTL sheets in Excel, no paid dependency by default |
| Hangfire on SQL Server | persistence/retries without new infrastructure |
| No Redis | not required at single-instance scale (see PROJECT_ASSESSMENT) |
