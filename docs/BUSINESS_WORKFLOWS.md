# Business Workflows

## Company onboarding (admin)

1. Step 1 — company: type (Individual / Legal), name, national id (10-digit کد ملی for individuals, 11-digit شناسه ملی for legal entities — checksum validated), registration number (legal only, required), contact mobile, address.
2. Step 2 — owner/manager: mobile, full name, optional national code. If a user with that mobile exists it is reused (must be active); otherwise it is created.
3. Step 3 — review → `POST /admin/companies` creates company + owner membership (`COMPANY_OWNER` unless another company role is chosen) in **one transaction**, audited.
Companies are never deleted, only deactivated. A deactivated company's members lose company-panel access immediately.

## Users and memberships

* Users are unique by normalized mobile. Admin can create, edit (mobile change revokes sessions), deactivate (revokes sessions), and grant system roles.
* Memberships: one **active** membership per (user, company); a user may belong to several companies with different roles. Membership has start/end dates; an ended or inactive membership no longer grants access.
* Extra company permissions can be granted per membership (only company-scope permissions).

## Excel user import

1. Download template (`/admin/users/import-template`): columns موبایل, نام و نام خانوادگی, کد ملی, کد پرسنلی (located by header text, Persian or English).
2. Upload (dry run): every row is validated — mobile format, name, national code checksum, duplicates within the file, inactive existing users; rows for users that already exist (or are already members of the chosen company) are **skipped**, not duplicated. Nothing is written except the job and its rows. Preview shows problems first.
3. Confirm → background job (Hangfire) creates users and, when a company was chosen, memberships with the chosen role, in batches of 250. Status: Validated → Queued → Processing → Completed/Failed. Re-confirm is a no-op; re-running a job never duplicates rows.
4. Error report: `/admin/users/import/{id}/errors` (xlsx) and `/summary` (JSON `{ totalRows, successCount, failedCount, errors:[{row, reason}] }`).

## Card issuance (serial generation)

* `POST /admin/cards/bulk-create` with `quantity` (≤ setting `cards.maxBulkCreate`, default 5000), optional expiration (default: now + `cards.defaultValidityMonths`), optional company, label and a client-generated `idempotencyKey`.
* Serials: 15 cryptographically random digits + Luhn check digit (16 digits, first digit non-zero). **Internal serial, not a payment card number.** Uniqueness: in-memory de-dup, DB pre-check, and unique index; on a collision race the whole batch retries (up to 3×).
* Same key + same parameters → the original batch is returned (`replayed: true`). Same key + different parameters → `409 IDEMPOTENCY_KEY_REUSED`.
* Batch export: xlsx / pdf of serials (audited).

## Card lifecycle

```
            assign to company / user (state, not status)
Created ──activate (needs holder who is an effective member)──► Active ◄──► Suspended
   │                                                              │            │
   └──────────► Cancelled ◄───────────────────────────────────────┴────────────┤
                                            Expired ◄──(date passed / job)─────┘
```

| From → To | Rule |
|---|---|
| Created → Active | holder + company required; holder must be an active, in-date member of an active company; expiration date in the future |
| Active → Suspended / Expired / Cancelled | allowed; reason required for Suspended/Cancelled |
| Suspended → Active | same checks as activation |
| Expired, Cancelled | terminal |

Assignment rules (`POST /admin/cards/assign`, all-or-nothing): company exists and is active; user (if given) exists, is active and is an effective member; card is not terminal; card is not held by another user; a card held by someone cannot move to another company. Assigning a user requires status Created or Suspended.
Unassign: only Created/Suspended cards (an Active card must be suspended first). `scope=user` keeps the company allocation; `scope=company` releases it too.
Every change writes `CardAssignmentHistory` and an audit entry. Optional SMS on assignment / activation (settings).

## Transactions and balances

* Transactions are **not created by this system**; they arrive from the configured `ITransactionProvider` via `CardDataSyncJob` (deduplicated by source + reference number) and are immutable. With no provider configured there are no transactions, and dashboards say so (`hasData: false`).
* Balances come from `IBalanceProvider`; `null` = unknown.
* Development demo data and the `Simulated` providers mark every row/balance as simulated; the UI labels them.

## SMS

Single, bulk (users / whole company / pasted mobiles, up to 20 000), card info SMS, automatic assignment/activation/expiry-reminder messages. Templates with placeholders. Bulk and notifications are queued and dispatched by background jobs (≤3 attempts per message, 5-minute retry sweep); delivery status is polled from the provider. OTP messages are sent synchronously and stored redacted.

## Reports

Report center with preview (paged) and export (xlsx/pdf, ≤50 000 rows, Persian RTL, Jalali dates, metadata header incl. "contains simulated data"). Company users get the same reports pinned to their company.

## Open business questions

1. Should ending a membership automatically suspend that person's cards in that company?
2. Who owns balances — this system (internal ledger, then manual charge/adjust UI is needed) or the card processor?
3. Should company managers be able to add/edit employees (the `company.members.manage` permission exists but no company-side write endpoints were built)?
4. Is the 16-digit serial printed on physical cards, and must it follow an issuer BIN/prefix?
5. Data retention periods for SMS history, audit logs, and transactions.
