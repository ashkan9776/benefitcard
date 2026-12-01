# Security

## Implemented controls

| Area | Control |
|---|---|
| Authentication | OTP only (no passwords); HMAC-hashed codes; 2-min expiry; 5 attempts; atomic consume (replay-safe); resend cooldown, per-mobile/per-IP hourly limits in SQL; generic responses (no account enumeration; SMS only sent to active users) |
| Sessions | server-side sessions validated on every request; 10-min access JWT; rotating refresh tokens with reuse detection; logout / deactivation / mobile change revoke sessions |
| Token storage | HttpOnly + Secure + SameSite=Strict cookies; refresh cookie path-scoped; no tokens in bodies or localStorage |
| CSRF | double-submit (`bc_csrf` cookie ↔ `X-CSRF-Token` header) on every unsafe cookie-authenticated request, plus SameSite=Strict |
| Authorization | default deny; area policies; per-action permissions; resource scope from server context; EF tenant filters with deny-by-default scope; 404 for foreign ids |
| Escalation | role-scope checks, no system permissions via memberships, last-admin / self-demotion / self-deactivation guards |
| Input | FluentValidation on every request DTO; model-binding errors in the standard envelope; whitelisted sort keys; search terms trimmed/capped; mobile and national-id checksum validation |
| SQL injection | EF Core parameterized queries only; no string-built SQL in application code |
| XSS | API returns JSON only with `Content-Security-Policy: default-src 'none'`; React escapes output; no `dangerouslySetInnerHTML` for user data (see frontend docs) |
| Headers | `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, `COOP`, `Cache-Control: no-store` on API, HSTS in production (API + Nginx), no `Server` header |
| CORS | disabled by default (same-origin deployment); explicit allow-list via `Cors__AllowedOrigins` only |
| Uploads | `.xlsx` only, ZIP magic-byte check, 5 MB limit (Kestrel/form limit 6 MB), max 10 000 rows, parsed in memory, never stored to disk or served back |
| Exports | same permission and scope as the screen (same code path), row cap 50 000, audited (`report.exported`), masked serials outside the admin area |
| Sensitive data | full card serial visible to system admins only; mobiles masked in audit/log entries; OTP codes redacted in `SmsMessages`; PANs (if an issuer is integrated) stored only as masked + HMAC |
| Audit | append-only (EF guard + DB triggers); sensitive actions, login attempts, OTP requests, denials, exports, report runs, SMS, settings changes |
| Errors | global handler; no stack traces outside Development; consistent codes |
| Rate limiting | per-IP global sliding window + stricter auth window in the API; Nginx `limit_req` at the edge |
| Secrets | none in source: keys and connection strings come from environment; startup refuses weak keys; mock/simulated adapters refused outside Development; Swagger and the dev SMS outbox off in Production |
| Transport | TLS terminated at Nginx (TLS 1.2/1.3), HTTP → HTTPS redirect |
| Containers | API runs as the non-root `app` user; health endpoint restricted at the production proxy |

## Tested scenarios

See TESTING.md — 31 security tests cover the 18 critical authorization scenarios plus token rotation/reuse, logout revocation, forged tokens,
CSRF, plaintext-secret leakage and OTP enumeration.

## Known gaps / recommendations

* **SMS relay uses plain HTTP.** The Batab Jam relay (`Sms__BatabJam__RelayBaseUrl`) is `http://`, as in the ERP: the relay password, the panel token and every OTP code
  cross the network unencrypted. Put TLS on the relay, or restrict it to a private network/VPN between the servers, before go-live. Rotate the panel password/token if
  the spreadsheet that carried them has been shared (it was received over Telegram).

* Next.js pages do not yet send a strict nonce-based CSP (only Nginx basics). Add one before go-live.
* Per-instance rate limiter: add Redis-backed or edge limits before running more than one API replica.
* No WAF / bot protection on `request-otp`; an SMS-pumping attacker is limited by per-IP and per-mobile caps but can still cost money across many IPs — consider CAPTCHA after N requests and a daily SMS budget alert.
* Dependency scanning (`dotnet list package --vulnerable`, `npm audit`) should run in CI.
* Penetration test and load test have **not** been performed.
