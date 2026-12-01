# Frontend Architecture

`frontend/benefit-card-web` — Next.js 16.4 (App Router, Turbopack), React 19.3, TypeScript (strict), Tailwind CSS 4.3, shadcn/ui on Radix,
TanStack Query 5 + TanStack Table, React Hook Form + Zod 4, Recharts 3, sonner, lucide-react, Vazirmatn (local via `@fontsource-variable/vazirmatn`).

## Layout

```
src/
├── app/                      routes only (thin pages that render feature views)
│   ├── (auth)/login, (auth)/verify-otp, select-context, unauthorized
│   ├── admin/{dashboard,companies[/new,/[id]],users[/import,/[id]],cards[/generate,/[id]],transactions,reports,sms,audit-logs,settings}
│   ├── company/{dashboard,cards[/[id]],employees[/[id]],transactions,reports}
│   └── me/{dashboard,cards[/[id]],transactions,profile}
├── features/                 one folder per area/module: views + TanStack Query hooks (api.ts)
│   ├── auth · admin/* · company · me · shared (reports-view, transactions-view, query helpers)
├── components/
│   ├── ui/                   shadcn primitives
│   ├── layout/ navigation/   app shell per area, sidebar, context switcher, demo banner
│   ├── tables/               reusable server-side DataTable
│   ├── forms/                FormField, LookupSelect, SimpleSelect, Jalali date input, confirm dialog
│   ├── cards/ charts/ dashboard/ reports/ common/   card visual, chart wrappers, KPI tiles, states
├── lib/
│   ├── api/                  typed client (client.ts) + ApiError (errors.ts)
│   ├── auth/                 session hooks (/auth/me), landing logic
│   ├── permissions/          permission catalogue, usePermission, <RequirePermission>
│   ├── validation/           Zod schemas, Iranian mobile / national-id rules
│   └── utils/                fa-IR number/money/date formatting, Jalali conversion, labels
├── proxy.ts                  Next 16 "proxy" (middleware): /api rewrite + logged-out redirect
└── types/api.ts              TS mirror of the backend Contracts (enums as string unions)
```

## Data flow

* **No raw `fetch` in components.** Every request goes through `lib/api/client.ts` and a feature hook (`features/*/api.ts`) built on TanStack Query.
* Client behaviour: `credentials: "include"`; `X-Request-Id` per request; `X-CSRF-Token` from the readable `bc_csrf` cookie on POST/PUT/PATCH/DELETE;
  30 s timeout via `AbortController` chained to TanStack's cancellation signal; typed `ApiError { status, code, message, details, requestId }` parsed from the backend envelope;
  GETs retried on network/5xx only; on 401 a **single-flight** `POST /auth/refresh` is shared by all concurrent requests, then the request is retried once —
  if refresh fails the query cache is cleared and the user is sent to `/login?next=…`. File upload (FormData) and download (Blob + `Content-Disposition` filename) helpers.
* Tokens are never visible to JavaScript (HttpOnly cookies); nothing auth-related is stored in localStorage. The only browser storage use is `sessionStorage` for the
  pending login mobile between the two OTP screens.
* List state (page, size, sort, search, filters) lives in URL search params (`useListParams`), so filters survive reload and are shareable. Search is debounced (300 ms).

## Same-origin routing

`src/proxy.ts` rewrites `/api/*` to `BACKEND_URL` (runtime env, default `http://localhost:5080`), so in development the browser talks only to `:3000`
and cookies are first-party. In production Nginx routes `/api` to the API directly. The proxy also redirects to `/login` when no session cookie exists
for `/admin`, `/company`, `/me` — a UX shortcut only.

## Auth & permissions in the UI

* `/login` (mobile, Persian/Arabic digits accepted) → `/verify-otp` (6-digit, auto-submit, resend countdown from `resendAfterSeconds`; in Development with the mock SMS provider the code is shown as a hint) → landing from `CurrentUserDto`:
  admin → `/admin/dashboard`; `requiresContextSelection` → `/select-context`; company context → `/company/dashboard`; otherwise `/me/dashboard`.
* Each area layout loads `/auth/me` and guards with `<RequirePermission>`; actions are hidden/disabled with `usePermission`. A context switcher in the header moves between
  system / company (`POST /auth/select-context`) / personal views. **The backend remains the only security boundary.**

## UX conventions

Loading skeletons, empty states, error states with retry (showing `requestId`), success toasts, confirmation dialogs for destructive actions
(suspend/cancel cards with required reason, deactivate company/user/member, bulk import confirm, bulk SMS confirm), disabled submit while pending,
server validation errors mapped onto fields, idempotency key generated once per serial-generation submission.

Simulated/demo data is labelled everywhere (`isSimulated`, `includesSimulated`, `isBalanceSimulated` → "شبیه‌سازی" badge; global demo banner from `/system/info`).
`hasData: false` / `balance: null` render as explicit "no data / unknown" — never as zero.

## Testing

Commands (run 2026-11-29): `npm run lint` ✅ · `npm run typecheck` ✅ · `npm test` ✅ **40 tests / 6 files** · `npm run build` ✅ (38 routes).

| File | Covers |
|---|---|
| `lib/api/client.test.ts` | CSRF header only on unsafe methods, single-flight refresh + retry, error envelope parsing, auth-failure handling |
| `lib/validation/validation.test.ts` | mobile normalization (Persian digits, +98), national code / legal id |
| `lib/utils/jalali.test.ts` | Jalali ↔ Gregorian conversion and formatting |
| `lib/permissions/guard.test.tsx` | `<RequirePermission>` renders / hides / fallback |
| `features/auth/login-form.test.tsx` | login form validation and submission |
| `components/tables/data-table.test.tsx` | loading, empty, error + retry, rows |

Browser end-to-end checks (Playwright driving Chrome against the production build + real API; scripts are not committed yet):
OTP login through the UI with Persian digits, 3-step company wizard incl. invalid national id, serial generation + Excel download, report PDF export,
card suspend → unassign → reassign via lookup dialog → activate, Excel import preview → confirm, URL-restored filter labels, screenshots of every panel
(desktop admin/company, 390 px mobile personal). Result: all passed with zero API or page errors.

## Known gaps

* No strict nonce-based Content-Security-Policy yet (basic security headers only, in `next.config.ts`).
* Playwright checks above were run ad hoc; they should be committed as an e2e suite and run in CI.
* No dark mode.
