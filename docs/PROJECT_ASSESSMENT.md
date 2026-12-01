# Project Assessment

_Date: 2026-11-29_

## Starting point

`/home/ashkan/Projects/senik/Senik_BonCard` was **empty** (no source, no documents, no screenshots, no reference image, no requirements files).
The only input was the master project prompt. Sibling folders under `~/Projects/senik/` (SenikBazargani WinForms ERP, SenikClient, SenikRestaurant,
MarketersManagementPanel) are unrelated codebases; nothing was reused from them, and nothing in them was modified.

Consequences:

- No existing architecture or technical debt to preserve — the stack requested in the prompt was adopted as-is (ASP.NET Core / .NET 10 LTS, EF Core 10, SQL Server, Next.js, Tailwind, shadcn/ui, TanStack).
- No reference image was available, so the visual design follows the palette and direction written in the prompt (see UI_DESIGN_SYSTEM.md).
- Every business rule that the prompt left open was decided explicitly and is recorded under **Assumptions** below and in BUSINESS_WORKFLOWS.md.

## Environment findings

| Item | Finding | Action |
|---|---|---|
| .NET SDK | not installed | installed .NET SDK 10.0.404 user-locally to `~/.dotnet` (no sudo) |
| Node | v26, npm 12 | used as-is |
| Docker | available, no buildx; container builds need `--network host` on this machine | Dockerfiles avoid BuildKit-only syntax |
| SQL Server | none | `mcr.microsoft.com/mssql/server:2022-latest` container (`benefitcard-sql`, port 14333) for dev; Testcontainers for tests |
| NuGet | .NET 11 packages are now "latest" | all packages pinned to the 10.0.x line via Central Package Management |

## Missing requirements / unknowns (critical — not fabricated)

| Unknown | Impact | What was built instead |
|---|---|---|
| SMS provider + credentials | resolved 2026-11-30: Batab Jam panel + Senik relay | `BatabJamSmsProvider` (see INTEGRATIONS.md); `Mock` (Development only) and `Disabled` remain |
| Card/payment system (issuer, PAN) | Card numbers are internal serials only | `ICardIssuerProvider` port, no-op adapter; 16-digit serial explicitly documented as **internal, not a PAN** |
| Transaction data source | No real transactions | `ITransactionProvider` + sync job; `None` default; `Simulated` adapter for Development only; demo seed rows flagged `IsSimulated` |
| Balance source | Balances are unknown (`null`) | `IBalanceProvider` + sync job; UI shows "نامشخص" rather than 0 |
| Stimulsoft / reporting licence | — | QuestPDF (Community licence — eligibility must be confirmed) + ClosedXML (MIT) behind `IReportRenderer` |
| Printer integration | — | print-friendly report views and PDF exports only |
| Existing accounting system | — | none; integration point would be another provider adapter |

## Assumptions (non-critical, chosen and documented)

1. A user can have at most **one active membership per company**, and memberships in many companies with different roles.
2. `COMPANY_OWNER` and `COMPANY_MANAGER` have the same read + export permissions by default. Employee management by company users is **not** granted by any role; it exists only as the explicitly grantable permission `company.members.manage` (no company-side write endpoints were built).
3. `EMPLOYEE` grants no company-panel access; employees use `/me`. Every authenticated active user has the baseline `me.*` permissions (data is always self-scoped).
4. Card lifecycle: assignment is state (`CompanyId`/`AssignedUserId`), not a status. Activation requires a holder who is an effective member. An **active card must be suspended before its holder is removed**. Expired/Cancelled are terminal.
5. Deactivating a membership does **not** automatically suspend that person's cards (business question — see Outstanding items).
6. Multi-card operations (assign/unassign) are **all-or-nothing**.
7. Transactions are immutable; corrections are new `Adjustment` rows referencing `CorrectsTransactionId` (no manual-posting UI/API was built — transactions only arrive from a provider).
8. Monetary values are stored in **Rial** with 2 decimal places of precision.
9. Monthly charts are grouped by **Jalali month**; daily aggregation uses UTC days (≤3.5 h boundary error, documented).
10. Redis was **not** introduced: OTP throttling is durable in SQL Server and works across instances; the built-in ASP.NET rate limiter is per-instance. Redis becomes worthwhile only with several API replicas (see DEPLOYMENT.md).

## Risks

| Risk | Mitigation |
|---|---|
| No production SMS adapter → nobody can log in in Production | Blocker #1 in IMPLEMENTATION_PLAN; adapter is a single class + one `switch` case |
| QuestPDF Community licence eligibility | configurable `Reports__QuestPdfLicense`; renderer is behind `IReportRenderer` |
| Demo data mistaken for real | demo seeding refused in Production; every simulated row/balance carries a flag rendered as a badge |
| Per-instance rate limiter when scaled out | DB-backed OTP limits are global; add Redis/edge limits before scaling out |
| Query filters relied on as the only guard | Not the case: explicit predicates in every service + global filters + 31 security tests |

## Implementation plan

See IMPLEMENTATION_PLAN.md for the phase-by-phase status.
