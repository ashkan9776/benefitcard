# Benefit Card Management System — سامانه مدیریت کارت رفاهی

Multi-tenant web system for managing companies, employees, benefit cards, transactions, reports and SMS, with mobile-OTP login,
role-based and resource-based authorization, and a Persian RTL UI.

| | |
|---|---|
| Backend | ASP.NET Core / .NET 10, EF Core 10, SQL Server 2022, Hangfire, Serilog, FluentValidation, QuestPDF, ClosedXML — `backend/` |
| Frontend | Next.js (App Router), TypeScript, Tailwind, shadcn/ui, TanStack Query/Table, RHF + Zod, Recharts — `frontend/benefit-card-web/` |
| Infra | Docker, docker compose, Nginx — `docker-compose*.yml`, `deploy/` |
| Docs | `docs/` — start with ARCHITECTURE.md, then AUTHENTICATION.md / AUTHORIZATION.md / SECURITY.md |

## Quick start (development)

```bash
docker run -d --name benefitcard-sql -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=Dev_Passw0rd!2026' -e MSSQL_PID=Developer -p 14333:1433 mcr.microsoft.com/mssql/server:2022-latest
cd backend && dotnet run --project src/BenefitCard.Api           # :5080, migrates + seeds demo data
cd frontend/benefit-card-web && npm ci && npm run dev             # :3000
```

Demo logins (OTP shown in the API console / `GET :5080/api/v1/dev/sms-outbox`): admin `09120000000`, company owner `09120000001`,
two-company user `09120000010`, employee `09120000100`. Demo data is labelled as simulated everywhere.

Tests: `cd backend && dotnet test` (Docker required); `cd frontend/benefit-card-web && npm test`.

Containers: the API Dockerfile, compose files and Nginx configs exist, but the frontend Dockerfile was deferred, so `docker compose up` for the full stack is **not yet runnable** (see docs/DEPLOYMENT.md).

## Status

Feature-complete for the specified modules. SMS goes through the **Batab Jam** panel in production (development uses a mock);
live delivery and OTP login were verified on 2026-11-30 — see `docs/INTEGRATIONS.md` and `docs/IMPLEMENTATION_PLAN.md`.
