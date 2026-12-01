# Testing

All numbers below come from actually running the suites (2026-11-29, .NET SDK 10.0.404, SQL Server 2022 container via Testcontainers).

## Backend

```bash
cd backend
dotnet test                      # requires Docker (Testcontainers starts SQL Server per test assembly)
dotnet test tests/BenefitCard.UnitTests        # no Docker needed
```

| Suite | Tests | Result | What it covers |
|---|---|---|---|
| `BenefitCard.UnitTests` | 70 | ✅ all passed | Batab Jam SMS adapter against a simulated relay (login + bearer token, ERP-identical PascalCase body, token reuse, re-login on 401, status codes 17/35/66/unknown, messageId 0, failed login, unreachable relay, 98-format, option validation), mobile normalization (Persian/Arabic digits, +98…), national-code and legal-id checksums, serial generation (16 digits, Luhn, uniqueness over 20 000, non-sequential), full card transition table, activation/assignment/unassignment rules, membership effectiveness window, company type rules, OTP code generation, HMAC hashing, weak-key rejection, refresh-token hashing, validators, SMS segment counting, Jalali helpers, paging clamps, **EF tenant filters** (default scope sees nothing; company/personal isolation), audit-log immutability guard |
| `BenefitCard.IntegrationTests` | 19 | ✅ all passed | OTP login + `me` + context selection, Persian-digit / +98 login, error envelope, company wizard (owner + membership), duplicate national id, optimistic concurrency (stale rowVersion → 409), users CRUD + duplicate mobile, self-deactivation guard, multi-company memberships, idempotent bulk generation + key-reuse conflict + batch PDF, assign → activate → suspend → unassign with history, audit and SMS, serial masking per area, Excel import dry run → confirm → users + memberships + row errors + idempotent confirm, non-Excel upload rejection, template, every admin report + xlsx (RTL) + pdf export, dashboards (scope, simulated flag, unknown balance), DB triggers (audit/transactions append-only), filtered unique membership index, health endpoints, lookup-by-id (lowercase ids, inactive items) |
| `BenefitCard.SecurityTests` | 31 | ✅ all passed | the 18 critical scenarios (below) + default-deny 401s, HttpOnly/SameSite cookies and no tokens in body, refresh rotation and reuse ⇒ session revoked, logout revokes access token, forged `alg:none` token, CSRF required, no plaintext OTP/refresh token in DB/audit/SMS, identical request-otp responses for known/unknown numbers |

### Critical authorization scenarios (requirements §25)

| # | Scenario | Test |
|---|---|---|
| 1 | Company A manager cannot access Company B cards | `S01_S05_company_manager_cannot_access_other_company_cards` |
| 2 | … nor Company B transactions | `S02_…` |
| 3 | Employee cannot access another employee's cards | `S03_S04_…` |
| 4 | … nor their transactions | `S03_S04_…` |
| 5 | Changing ids in URLs grants nothing (404) | `S01_S05_…`, `S03_S04_…` |
| 6 | Changing CompanyId in query / report filters / context grants nothing | `S06_…` |
| 7 | Inactive users cannot authenticate; live sessions die | `S07_…` |
| 8 | Inactive memberships lose company access | `S08_…` |
| 9 | Expired OTP rejected | `S09_…` |
| 10 | OTP cannot be reused | `S10_…` |
| 11 | Excessive attempts blocked (+ request throttling) | `S11_…`, `S11b_…` |
| 12 | System admin has system-wide access | `S12_…` |
| 13 | Company manager cannot call admin APIs (7 endpoints, denials audited) | `S13_…` |
| 14 | Exports enforce the same authorization and scope | `S14_…` |
| 15 | Bulk operations check every resource, atomically | `S15_…` |
| 16 | Role escalation impossible | `S16_…` |
| 17 | Card cannot be assigned to a non-member | `S17_…` |
| 18 | Invalid / unauthorized status transitions rejected | `S18_…` |

Additionally verified manually: production-mode container refuses `Sms__Provider=Mock`; Swagger and `/api/v1/dev/sms-outbox` return 404 in Production; health is green.

## Frontend

```bash
cd frontend/benefit-card-web
npm run lint && npm run typecheck && npm test && npm run build
```

Results: lint ✅, typecheck ✅, **40 tests in 6 files ✅**, production build ✅ (38 routes). Details and the browser end-to-end checks
(11 workflows driven through Chrome against the real API, all passing with zero errors) are in FRONTEND_ARCHITECTURE.md.

## Not done

Load/performance testing, penetration testing, and a committed Playwright e2e suite in CI (the browser checks were run ad hoc) — see IMPLEMENTATION_PLAN.md.
