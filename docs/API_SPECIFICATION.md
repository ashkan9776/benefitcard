# API Specification

Base path: `/api/v1`. JSON, camelCase, enums as strings. Interactive documentation: **`/swagger`** (Development, or any environment with `Swagger__Enabled=true`). A static copy of the OpenAPI 3.0 document is kept in
[`docs/openapi.json`](openapi.json) for client generation and review without running the backend (regenerate it after API changes).
Every operation documents its summary, required permission/area, security schemes (cookie + CSRF header, or Bearer), all error responses with examples,
and binary content for file downloads. The table below was generated from that document; an integration test (`OpenApiTests`) fails if any endpoint loses
its summary, security or error documentation, or if the spec stops validating.

## Conventions

**Success envelope**

```json
{ "success": true, "data": { }, "requestId": "0HNQ…" }
```

**Error envelope** (all errors, including 401/403/429 produced by middleware)

```json
{ "success": false, "error": { "code": "VALIDATION_ERROR", "message": "اطلاعات ارسال‌شده معتبر نیست.", "details": [ { "field": "mobile", "message": "…" } ] }, "requestId": "…" }
```

| HTTP | `error.code` examples |
|---|---|
| 400 | `VALIDATION_ERROR`, `INVALID_OTP`, `OTP_ATTEMPTS_EXCEEDED` |
| 401 | `UNAUTHORIZED`, `TOKEN_EXPIRED`, `REFRESH_INVALID`, `REFRESH_EXPIRED`, `SESSION_REVOKED` |
| 403 | `FORBIDDEN`, `COMPANY_CONTEXT_REQUIRED`, `CSRF_FAILED` |
| 404 | `NOT_FOUND` (also returned for resources outside the caller's tenant — existence is not disclosed) |
| 409 | `CONFLICT`-family: `DUPLICATE_*`, `CONCURRENCY_CONFLICT`, `INVALID_STATUS_TRANSITION`, `CARD_NOT_ASSIGNABLE`, `NOT_A_MEMBER`, `IDEMPOTENCY_KEY_REUSED`, `LAST_ADMIN`, `SELF_DEMOTION` … |
| 429 | `RATE_LIMITED` (with `Retry-After`) |
| 500 | `SERVER_ERROR` (no internals outside Development) |

**Paging**: `page` (1-based), `pageSize` (1–100), `search`, `sort` (whitelisted key per endpoint), `order` (`asc`/`desc`). Response `data` = `{ items, page, pageSize, totalCount, totalPages }`.
Unknown sort keys fall back to the default sort.

**Dates**: `DateOnly` = `yyyy-MM-dd` (Gregorian; the UI converts to/from Jalali). Timestamps are ISO-8601 with offset. Date-range filters (`from`, `to`) are inclusive days in Iran time.

**Optimistic concurrency**: detail DTOs carry `rowVersion` (base64). `PUT` bodies must send it back; a stale value yields `409 CONCURRENCY_CONFLICT`.

**Request id**: send `X-Request-Id` (≤64 `[A-Za-z0-9-_]`) to correlate; the server echoes it (or its own) in the `X-Request-Id` response header, the envelope and every log/audit entry.

**Authentication**: browser clients use HttpOnly cookies set by `verify-otp`/`refresh` (see AUTHENTICATION.md). Every unsafe request authenticated by cookie must send `X-CSRF-Token` equal to the `bc_csrf` cookie.
`Authorization: Bearer <access token>` is also accepted (no CSRF needed) for non-browser clients.

**Authorization**: every endpoint requires authentication unless listed as anonymous (`auth/request-otp`, `auth/verify-otp`, `auth/refresh`, `auth/logout`, `system/info`, health checks).
`/admin/*` requires a system role **and** the per-action permission (see AUTHORIZATION.md). `/company/*` requires a validated company context. `/me/*` is always the caller.

## Key payloads

| Endpoint | Body |
|---|---|
| `POST auth/request-otp` | `{ "mobile": "09123456789" }` → `{ message, expiresInSeconds, resendAfterSeconds }` (identical for unknown numbers) |
| `POST auth/verify-otp` | `{ "mobile", "code" }` → `CurrentUserDto` + cookies |
| `POST auth/select-context` | `{ "companyId": "<guid>" \| null }` → `CurrentUserDto` |
| `POST admin/companies` | `{ companyType: "Individual"\|"Legal", name, nationalId, registrationNumber, mobile, address, owner: { mobile, fullName, nationalCode }, ownerRoleCode? }` |
| `PUT admin/companies/{id}` | same company fields + `rowVersion` |
| `PATCH …/status` | `{ isActive, reason? }` |
| `POST admin/companies/{companyId}/members` | `{ userId? \| (mobile, fullName, nationalCode?), roleCode, startDate?, employeeCode?, jobTitle?, extraPermissions?: ["company.members.manage"] }` |
| `PUT admin/users/{id}/system-roles` | `{ roleCodes: ["SYSTEM_ADMIN"] }` |
| `POST admin/users/import` | multipart: `file` (.xlsx ≤5 MB, ≤10 000 rows), `companyId?`, `roleCode?` → `ImportJobDto` (dry run) |
| `POST admin/users/import/{jobId}/confirm` | — → queued background import (idempotent) |
| `POST admin/cards` | `{ expirationDate?, companyId?, label? }` |
| `POST admin/cards/bulk-create` | `{ quantity, expirationDate?, companyId?, label?, idempotencyKey }` → `{ batchId, replayed, cards: [{ id, serial }] }` |
| `POST admin/cards/assign` | `{ cardIds: [], companyId, userId?, reason? }` — all-or-nothing |
| `POST admin/cards/unassign` | `{ cardIds: [], scope: "user"\|"company", reason? }` — all-or-nothing |
| `PATCH admin/cards/{id}/status` | `{ status, reason? (required for Suspended/Cancelled), rowVersion? }` |
| `POST admin/sms/send` | `{ userId? \| mobile?, templateCode? \| body? }` |
| `POST admin/sms/bulk` | `{ recipientType: "users"\|"company"\|"mobiles", userIds?, companyId?, mobiles?, templateCode? \| body? }` |
| `POST admin/reports/export`, `POST company/reports/export` | `{ reportCode, format: "xlsx"\|"pdf", filters?: { from, to, companyId, userId, status, type, search } }` → file. Company area ignores `companyId`. |
| `PUT admin/settings` | `{ values: { "cards.defaultValidityMonths": "36", … } }` (whitelisted keys only) |
| `PUT me/profile` | `{ fullName, email? }` |

Report codes: `summary, companies, cards, assignments, transactions, balances, expired-cards, suspended-cards, users, sms, audit` (admin) and
`summary, cards, assignments, transactions, balances, expired-cards, suspended-cards, members` (company).

## Endpoints

### Authentication

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| POST | `/api/v1/auth/logout` | anonymous | — | Revokes the current session and its refresh tokens and clears the auth cookies. |
| GET | `/api/v1/auth/me` | signed-in | — | The signed-in user: profile, system roles, effective permissions, current company context and the companies available for context selection. |
| POST | `/api/v1/auth/refresh` | anonymous | — | Rotates the refresh token (reuse of an old token revokes the session). |
| POST | `/api/v1/auth/request-otp` | anonymous | — | Sends a one-time code. Always returns the same generic response (no account enumeration). |
| POST | `/api/v1/auth/select-context` | signed-in | — | Selects the company context for this session. The membership is validated server-side. |
| POST | `/api/v1/auth/verify-otp` | anonymous | — | Verifies the code, creates a session, and sets HttpOnly auth cookies. |

### System

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/system/info` | anonymous | — | Public, non-sensitive flags the UI needs (demo banner, simulated-data labels). |

### Admin · Dashboard

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/dashboard` | dashboard.read | — | System-wide KPIs: companies, users, card status counts, transaction volume (flagged when simulated), 12-month card issuance and transaction trends (Jalali months), top companies and recent audit activity. |

### Admin · Companies

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/companies` | companies.read | CompanyType, IsActive, Page, PageSize, Search, Sort, Order | Paged list of companies. Filters: companyType, isActive, search (name, national id, mobile, owner). Sort keys: name, createdAt, nationalId, cardCount, memberCount, isActive. |
| POST | `/api/v1/admin/companies` | companies.create | — | Creates a company and its owner membership in one transaction. The owner is matched by mobile (reused if active) or created. Individual: 10-digit national code; Legal: 11-digit national id + registration number. |
| GET | `/api/v1/admin/companies/{id}` | companies.read | — | Company details with card and member counts. Returns rowVersion for optimistic concurrency. |
| PUT | `/api/v1/admin/companies/{id}` | companies.update | — | Updates company data. Send the rowVersion from the last read; a stale value returns 409 CONCURRENCY_CONFLICT. |
| PATCH | `/api/v1/admin/companies/{id}/status` | companies.update | — | Activates or deactivates a company (never deleted). Members of an inactive company lose company-panel access immediately. |

### Admin · Memberships

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/companies/{companyId}/members` | companies.read | IsActive, RoleCode, Page, PageSize, Search, Sort, Order | Paged members of a company. Filters: isActive, roleCode, search (name, mobile, employee code, national code). |
| POST | `/api/v1/admin/companies/{companyId}/members` | memberships.manage | — | Adds a member: an existing user (userId) or find-or-create by mobile + fullName. Only company roles and company-scope extra permissions are accepted. One active membership per user and company. |
| GET | `/api/v1/admin/companies/{companyId}/members/{memberId}` | companies.read | — | One membership of the company. |
| PUT | `/api/v1/admin/companies/{companyId}/members/{memberId}` | memberships.manage | — | Changes role, employee code, job title, end date and extra company permissions. Requires rowVersion. |
| PATCH | `/api/v1/admin/companies/{companyId}/members/{memberId}/status` | memberships.manage | — | Activates or deactivates a membership (deactivation sets the end date). |

### Admin · Users

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/users` | users.read | IsActive, CompanyId, IsSystemAdmin, Page, PageSize, Search, Sort, Order | Paged users. Filters: isActive, companyId (active member of), isSystemAdmin, search (name, mobile, national code). |
| POST | `/api/v1/admin/users` | users.create | — | Creates a user. Mobile is normalized to 09xxxxxxxxx and must be unique. |
| GET | `/api/v1/admin/users/{id}` | users.read | — | User details with system roles, memberships and assigned cards (full serials). |
| PUT | `/api/v1/admin/users/{id}` | users.update | — | Updates a user. Changing the mobile (login identifier) revokes all of the user's sessions. Requires rowVersion. |
| GET | `/api/v1/admin/users/{id}/activity` | audit.read | Page, PageSize, Search, Sort, Order | Audit entries performed by or about the user. |
| PATCH | `/api/v1/admin/users/{id}/status` | users.update | — | Activates or deactivates a user. Deactivation revokes all sessions immediately. You cannot deactivate yourself. |
| PUT | `/api/v1/admin/users/{id}/system-roles` | roles.assign | — | Replaces the user's system roles (e.g. SYSTEM_ADMIN). Self-demotion and removing the last active admin are rejected. |
| GET | `/api/v1/admin/users/import` | users.import | Page, PageSize, Search, Sort, Order | Paged history of import jobs. |
| POST | `/api/v1/admin/users/import` | users.import | — | Upload + validate (dry run). Nothing is created until the job is confirmed. |
| GET | `/api/v1/admin/users/import-template` | users.import | — | Downloads the Excel template for user import (columns: موبایل, نام و نام خانوادگی, کد ملی, کد پرسنلی). |
| GET | `/api/v1/admin/users/import/{jobId}` | users.import | — | Import job status with a preview of up to 200 rows (problem rows first). |
| POST | `/api/v1/admin/users/import/{jobId}/cancel` | users.import | — | Cancels a validated (not yet confirmed) import. |
| POST | `/api/v1/admin/users/import/{jobId}/confirm` | users.import | — | Queues the validated import for background processing. Idempotent; a failed job can be retried (already imported rows are skipped). |
| GET | `/api/v1/admin/users/import/{jobId}/errors` | users.import | — | Downloads the rows that were invalid, skipped or failed, with reasons, as Excel. |
| GET | `/api/v1/admin/users/import/{jobId}/summary` | users.import | — | Import result: totals and row-level errors ({ row, reason }). |

### Admin · Cards

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/cards` | cards.read | Status, CompanyId, UserId, Assigned, ExpiresFrom, ExpiresTo, BatchId, Page, PageSize, Search, Sort, Order | Paged cards (full serials). Filters: status, companyId, userId, assigned, expiresFrom/expiresTo, batchId, search (serial, holder, mobile, company, label). |
| POST | `/api/v1/admin/cards` | cards.create | — | Issues one card with a random 16-digit internal serial (Luhn check digit). Optional company and expiration (default from settings). |
| GET | `/api/v1/admin/cards/{id}` | cards.read | — | Card details: status, allowed next statuses, holder, balance (null = unknown), assignment history, rowVersion. |
| POST | `/api/v1/admin/cards/{id}/send-sms` | sms.send | — | Queues an SMS to the card holder using a template (default CARD_INFO). |
| PATCH | `/api/v1/admin/cards/{id}/status` | cards.status.update | — | Changes card status following the lifecycle rules (Created→Active/Cancelled, Active↔Suspended, →Expired/Cancelled). Activation requires a holder who is an effective member. Reason required for Suspended/Cancelled. |
| GET | `/api/v1/admin/cards/{id}/transactions` | transactions.read | From, To, CompanyId, UserId, CardId, Type, Status, MinAmount, MaxAmount, Page, PageSize, Search, Sort, Order | Paged transactions of one card. |
| POST | `/api/v1/admin/cards/assign` | cards.assign | — | Assigns cards to a company and optionally to an active member. All-or-nothing: if any card is not assignable nothing changes and 409 lists the failing cards. |
| GET | `/api/v1/admin/cards/batches` | cards.read | Page, PageSize, Search, Sort, Order | Paged list of card generation batches. |
| GET | `/api/v1/admin/cards/batches/{batchId}/export` | reports.export | format | Downloads the serials of a batch. format = xlsx (default) or pdf. |
| POST | `/api/v1/admin/cards/bulk-create` | cards.create | — | Generates N unique random serials atomically. Idempotent on IdempotencyKey. |
| POST | `/api/v1/admin/cards/unassign` | cards.assign | — | Removes the holder (scope=user) or also releases the company (scope=company). Only Created/Suspended cards. All-or-nothing. |

### Admin · Transactions

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/transactions` | transactions.read | From, To, CompanyId, UserId, CardId, Type, Status, MinAmount, MaxAmount, Page, PageSize, Search, Sort, Order | Paged transactions across all companies. Filters: from/to (dates), companyId, userId, cardId, type, status, minAmount/maxAmount, search (reference, merchant). |
| GET | `/api/v1/admin/transactions/{id}` | transactions.read | — | One transaction. Transactions are immutable. |

### Admin · Reports

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/reports` | reports.read | — | Available admin reports and the filters each accepts. |
| GET | `/api/v1/admin/reports/{code}` | reports.read | From, To, CompanyId, UserId, Status, Type, Page, PageSize, Search, Sort, Order | Runs a report and returns one page of rows (preview). code: summary, companies, cards, assignments, transactions, balances, expired-cards, suspended-cards, users, sms, audit. |
| POST | `/api/v1/admin/reports/export` | reports.export | — | Exports a report as xlsx or pdf (RTL, Jalali dates, max 50,000 rows). Audited. |

### Admin · SMS

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| POST | `/api/v1/admin/sms/bulk` | sms.send | — | Queues an SMS to many recipients: users (userIds), company (all active members), or mobiles. Max 20,000. Dispatched in the background. |
| GET | `/api/v1/admin/sms/messages` | sms.read | Status, Category, BatchId, CompanyId, From, To, Page, PageSize, Search, Sort, Order | Paged SMS history. Filters: status, category, batchId, companyId, from/to, search (mobile, text). |
| POST | `/api/v1/admin/sms/preview` | sms.send | — | Renders a template or text (with a user's name if given) and returns length and SMS segment count. |
| POST | `/api/v1/admin/sms/send` | sms.send | — | Sends one SMS to a user (userId) or a mobile, from a template or free text. Sent synchronously through the configured provider. |
| GET | `/api/v1/admin/sms/templates` | sms.read | — | All SMS templates. Placeholders: {name} {company} {card} {expiry} {status} {signature}. |
| POST | `/api/v1/admin/sms/templates` | settings.manage | — | Creates an SMS template. |
| PUT | `/api/v1/admin/sms/templates/{id}` | settings.manage | — | Updates an SMS template (system template codes cannot change). |

### Admin · Audit log

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/audit-logs` | audit.read | From, To, ActorUserId, Action, EntityType, EntityId, CompanyId, Result, Page, PageSize, Search, Sort, Order | Paged audit log. Filters: from/to, actorUserId, action (prefix), entityType, entityId, companyId, result, search. |
| GET | `/api/v1/admin/audit-logs/{id}` | audit.read | — | One audit entry with old/new values. |
| GET | `/api/v1/admin/audit-logs/actions` | audit.read | — | Distinct audit action names (for filter drop-downs). |

### Admin · Settings

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/settings` | settings.manage | — | Business settings with current values (secrets are never exposed here). |
| PUT | `/api/v1/admin/settings` | settings.manage | — | Updates whitelisted settings; unknown keys or invalid values return 400. |

### Admin · Lookups

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/admin/lookups/companies` | companies.read | search, id | Up to 20 active companies matching search; or exactly one by id (also inactive) to label a pre-selected value. |
| GET | `/api/v1/admin/lookups/permissions` | users.read | scope | Permission catalogue, optionally filtered by scope (System / Company). |
| GET | `/api/v1/admin/lookups/roles` | users.read | — | Roles with scope and permission codes. |
| GET | `/api/v1/admin/lookups/users` | users.read | search, companyId, id | Up to 20 active users matching search (optionally members of companyId); or exactly one by id. |

### Company panel

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/company/cards` | company.cards.read | Status, CompanyId, UserId, Assigned, ExpiresFrom, ExpiresTo, BatchId, Page, PageSize, Search, Sort, Order | Paged cards of the caller's company (masked serials). Search by holder, mobile, label or the last 4 serial digits. companyId filters are ignored. |
| GET | `/api/v1/company/cards/{id}` | company.cards.read | — | One card of the caller's company; 404 for cards of other companies. |
| GET | `/api/v1/company/cards/{id}/transactions` | company.transactions.read | From, To, CompanyId, UserId, CardId, Type, Status, MinAmount, MaxAmount, Page, PageSize, Search, Sort, Order | Paged transactions of one card of the caller's company. |
| GET | `/api/v1/company/dashboard` | company.dashboard.read | — | Dashboard of the caller's company (company comes from the session, never from the request). |
| GET | `/api/v1/company/members` | company.members.read | IsActive, RoleCode, Page, PageSize, Search, Sort, Order | Paged employees/members of the caller's company. |
| GET | `/api/v1/company/members/{id}` | company.members.read | — | One membership of the caller's company. |
| GET | `/api/v1/company/reports` | company.reports.read | — | Reports available in the company panel. |
| GET | `/api/v1/company/reports/{code}` | company.reports.read | From, To, CompanyId, UserId, Status, Type, Page, PageSize, Search, Sort, Order | Runs any company report by code (summary, cards, assignments, transactions, balances, expired-cards, suspended-cards, members). |
| GET | `/api/v1/company/reports/cards` | company.reports.read | From, To, CompanyId, UserId, Status, Type, Page, PageSize, Search, Sort, Order | Company card report (one page). |
| POST | `/api/v1/company/reports/export` | company.reports.export | — | Exports a company report as xlsx or pdf. Always limited to the caller's company. |
| GET | `/api/v1/company/reports/summary` | company.reports.read | From, To, CompanyId, UserId, Status, Type, Page, PageSize, Search, Sort, Order | Company summary report (key metrics). |
| GET | `/api/v1/company/reports/transactions` | company.reports.read | From, To, CompanyId, UserId, Status, Type, Page, PageSize, Search, Sort, Order | Company transaction report (one page). |
| GET | `/api/v1/company/transactions` | company.transactions.read | From, To, CompanyId, UserId, CardId, Type, Status, MinAmount, MaxAmount, Page, PageSize, Search, Sort, Order | Paged transactions of the caller's company. |
| GET | `/api/v1/company/transactions/{id}` | company.transactions.read | — | One transaction of the caller's company. |

### Personal panel

| Method | Path | Access | Query | Description |
|---|---|---|---|---|
| GET | `/api/v1/me/balance` | me.cards.read | — | Own card balances with source and timestamp; null balance means no balance source. |
| GET | `/api/v1/me/cards` | me.cards.read | Status, CompanyId, UserId, Assigned, ExpiresFrom, ExpiresTo, BatchId, Page, PageSize, Search, Sort, Order | Own cards (masked serials). |
| GET | `/api/v1/me/cards/{id}` | me.cards.read | — | One of the caller's own cards; 404 otherwise. |
| GET | `/api/v1/me/dashboard` | me.dashboard.read | — | Personal dashboard: own cards, this/last month spending, balances (null = unknown), 6-month spending trend, recent transactions. |
| GET | `/api/v1/me/profile` | signed-in | — | Own profile. |
| PUT | `/api/v1/me/profile` | me.profile.update | — | Updates own full name and email (mobile can only be changed by an administrator). |
| GET | `/api/v1/me/reports/transactions` | me.transactions.read | from, to | Own spending report for a date range (default last 6 months, max 2 years): totals by type and per Jalali month. |
| GET | `/api/v1/me/transactions` | me.transactions.read | From, To, CompanyId, UserId, CardId, Type, Status, MinAmount, MaxAmount, Page, PageSize, Search, Sort, Order | Own transactions (paged). userId filters are ignored. |
| GET | `/api/v1/me/transactions/{id}` | me.transactions.read | — | One of the caller's own transactions. |

Development-only (hidden from OpenAPI): `GET /api/v1/dev/sms-outbox?mobile=` — mock SMS outbox (includes OTP codes); 404 unless Development with the mock SMS provider.

Health: `GET /health/live` (process), `GET /health/ready` (database).
