# Implementation Plan & Status

Legend: ✅ done and tested · 🟡 partial · ⛔ blocked on external input · ⬜ not started

| Phase | Item | Status |
|---|---|---|
| 1 Assessment & architecture | assessment, architecture, data model, permissions, API conventions, docs | ✅ |
| 2 Foundation | backend solution (Clean Architecture), EF Core + SQL Server, Serilog, error handling, Swagger, Docker, Nginx | ✅ |
| 2 Foundation | frontend project, design system, RTL | ✅ |
| 3–9 Frontend | all admin / company / personal pages wired to the API | ✅ |
| 3 Authentication | OTP (hashing, expiry, attempts, replay, throttling), SMS port, JWT + rotating refresh, sessions, revocation, context selection | ✅ |
| 4 Authorization | roles, permissions, memberships, grants, policies, tenant scope + query filters, resource authorization, security tests | ✅ |
| 5 Companies & users | company CRUD + status, users CRUD + status + system roles, memberships, Excel import (dry run → confirm → job, error report) | ✅ |
| 6 Cards | entities, lifecycle rules, serial generation (random + Luhn, unique, idempotent bulk), assignment/unassignment + history | ✅ |
| 7 Transactions | immutable ledger, provider port + sync job, queries/filters for all three panels | ✅ (no real provider ⛔) |
| 8 Dashboards | admin / company / personal aggregates, Jalali monthly series, simulated-data flags | ✅ |
| 9 Reports & SMS | 12 report definitions, xlsx/pdf export, SMS single/bulk/templates/history/delivery status, background jobs, audit logs | ✅ |
| 10 Hardening | security tests, integration tests, error handling | ✅ |
| 10 Hardening | load testing, penetration test, monitoring dashboards, CSP for web, committed e2e suite | ⬜ |
| — | frontend Dockerfile / full container-stack verification | ⏸ deferred by request |

## Production blockers

1. ✅ **SMS** — Batab Jam adapter implemented, unit-tested and verified live (real OTP delivered and used to sign in, 2026-11-30). Remaining: TLS/private network on the relay.
2. ⛔ Card processor integration for transactions / balances (or a decision that balances are internal, which then needs charge/adjust endpoints + UI).
3. ⬜ TLS certificates, production SQL Server licence/login, backups (see DEPLOYMENT.md).
4. ⬜ Confirm QuestPDF licence eligibility.

## Next steps (priority order)

1. Put TLS (or a private network) on the SMS relay; add CAPTCHA / daily SMS budget alert for `request-otp`.
2. Decide balance ownership; integrate the processor (`ITransactionProvider`, `IBalanceProvider`, `ICardIssuerProvider`).
3. Answer the open business questions in BUSINESS_WORKFLOWS.md (membership end ⇒ card suspension, company-side employee management).
4. Strict CSP with nonces for the web app; Redis/edge rate limiting before scaling out.
5. Load test (k6) dashboards, reports and bulk generation at expected volumes; add covering indexes as measured.
6. CI pipeline: build, all test suites (Testcontainers needs Docker in CI), `dotnet list package --vulnerable`, `npm audit`, image build + scan.
7. Asynchronous large exports (`ReportJobs`) if exports above 50 000 rows are needed.
