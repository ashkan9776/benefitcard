# Changelog

## 0.3.0 — 2026-12-01

- **Complete Swagger / OpenAPI documentation**: summaries on all 88 operations; per-operation access notes (area + required permission);
  security schemes `cookieAuth` + `csrfHeader` (unsafe methods) or `bearerAuth`; standard error responses (400/401/403/404/409/429/500) with the
  `ApiErrorResponse` schema and Persian examples; binary Excel/PDF responses for file downloads; readable tags, schema names and unique operationIds.
- Swagger UI: sends cookies and the CSRF header automatically, so the full OTP login and protected calls work from "Try it out".
- Typed responses replaced the remaining untyped `object` results (roles, permissions, refresh, card SMS).
- Static copy of the spec in `docs/openapi.json`; `OpenApiTests` (5 tests) validate the spec and its completeness.

## 0.2.0 — 2026-11-30

- **Batab Jam SMS provider** (`Sms__Provider=BatabJam`): relay login + `/SMS/Send`, identical to the Senik ERP integration; full Messages/Send status-code mapping;
  login-token caching with re-login; startup validation; refuses to run together with demo mode. 12 new unit tests (70 total).
- Credentials kept out of the repository (user-secrets in development, `BATABJAM_*` environment variables in production).
- Verified live: real OTP delivered to a phone through the relay (messageId 73416377) and used to sign in.
- Dependency hygiene: pinned Newtonsoft.Json 13.0.4 for all projects (an older vulnerable version, GHSA-5crp-9r3c-p9vr, was resolved in test projects);
  replaced the obsolete QuestPDF font call. Backend builds with 0 warnings; `dotnet list package --vulnerable` and `npm audit` report no vulnerabilities.

## 0.1.0 — 2026-11-29

Initial implementation from an empty repository.

### Backend
- .NET 10 Clean Architecture solution: Domain, Contracts, Application, Infrastructure, Api; Central Package Management pinned to the 10.0.x line.
- SQL Server schema via EF Core migrations `InitialCreate` and `AppendOnlyTriggers`.
- Mobile OTP authentication, server-side sessions, rotating refresh tokens with reuse detection, HttpOnly cookies, CSRF double-submit.
- RBAC with system roles, company memberships, per-membership grants; tenant isolation via explicit scoping + EF global query filters.
- Companies, users, memberships, Excel import (dry run + background job), cards (random Luhn serials, idempotent bulk generation, lifecycle, assignment history), transactions (immutable, provider sync), dashboards, 12 reports with xlsx/pdf export, SMS (templates, single/bulk, retries, delivery status), audit logs, settings.
- Hangfire background jobs; demo seed (Development only, all data flagged simulated).
- 108 automated backend tests (58 unit, 19 integration, 31 security).

### Frontend
- Next.js 16 RTL web app: admin, company and personal panels, OTP login, context switching, reusable server-side DataTable, Jalali dates, simulated-data labelling.
- 40 unit/component tests; production build verified; browser workflows verified against the real API.

### Fixes found during verification
- Lookup ids were returned in uppercase (SQL-side GUID formatting) → dropdown selection state never matched; now formatted in .NET.
- Pre-selected company in lookups showed a generic "selected" label → lookups resolve labels by id (`?id=`).
- Admin report center also requested the company report catalogue (403) → each panel only loads its own.
- Failed import jobs could not be retried → they now fail cleanly and can be re-confirmed.

### Infrastructure
- Dockerfile (non-root, health check), docker-compose (local), docker-compose.production (TLS Nginx), Nginx configs, `.env.example`.
