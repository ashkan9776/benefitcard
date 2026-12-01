# Authentication (mobile + OTP)

There are **no passwords**. A user signs in by proving control of their registered mobile number.

## Flow

```
POST /auth/request-otp {mobile}
  ├─ normalize mobile (Persian/Arabic digits, +98/0098/98/9xxxxxxxxx → 09xxxxxxxxx)
  ├─ throttle: 60 s resend cooldown, 5/hour per mobile, 30/hour per IP (durable, in SQL) + per-IP edge limiter
  ├─ invalidate outstanding codes for that mobile
  ├─ 6-digit code from RandomNumberGenerator; store HMAC-SHA256(key, "otp:{otpId}:{code}") only
  ├─ SMS sent ONLY if an active user exists; the response and throttling are identical either way (no enumeration)
  └─ audit auth.otp.requested (mobile masked)

POST /auth/verify-otp {mobile, code}
  ├─ block if ≥10 failed verifications for the mobile within an hour
  ├─ latest unconsumed, non-invalidated OTP; expired → INVALID_OTP
  ├─ attempt counter; 5 wrong attempts invalidate the code (OTP_ATTEMPTS_EXCEEDED)
  ├─ constant-time hash comparison
  ├─ atomic consume: UPDATE … WHERE ConsumedAt IS NULL (concurrent replay cannot both succeed)
  ├─ user must still be active
  ├─ create UserSession (auto-select company when the user is not an admin and has exactly one manageable company)
  ├─ issue access JWT (10 min) + refresh token (14 days, rotating), session lifetime 30 days
  └─ audit auth.login.succeeded / auth.login.failed (with reason)
```

## Tokens and cookies

| Cookie | Content | Flags |
|---|---|---|
| `bc_at` | access JWT (HS256; claims `sub`, `sid`, `jti` only) | HttpOnly, Secure (prod), SameSite=Strict, Path=/ |
| `bc_rt` | 48 random bytes, base64url; DB stores SHA-256 | HttpOnly, Secure, SameSite=Strict, **Path=/api/v1/auth** |
| `bc_csrf` | random value for double-submit | readable by JS, Secure, SameSite=Strict |

Tokens are never returned in response bodies and the web client never stores them (no localStorage).
Non-browser clients may send `Authorization: Bearer <jwt>`; such requests are exempt from CSRF checks.

## Per-request validation

The JWT only identifies `(user, session)`. On every request `PrincipalResolver` loads from the database: session not revoked/expired, user active,
system roles → permissions, and the selected company's membership (active, within dates, company active, role permissions + explicit grants).
Deactivating a user, revoking a session or ending a membership therefore takes effect **on the next request**, not when the token expires.

## Refresh / rotation / reuse detection

`POST /auth/refresh` (cookie `bc_rt`): the presented token is revoked and replaced. If an **already-rotated** token is presented more than 20 s after rotation
(the grace window covers parallel tabs), it is treated as stolen: the entire session and all its refresh tokens are revoked and `auth.refresh.reuse-detected` is audited.

## Context selection

`POST /auth/select-context {companyId|null}` — the server checks the company is in the caller's *available companies* (effective membership whose permissions include `company.dashboard.read`) and stores it on the session. The client never sends a role.

## Logout and revocation

`POST /auth/logout` revokes the session and its refresh tokens and clears cookies. Admin deactivation of a user, or a mobile number change, revokes all of that user's sessions.

## Configuration

`Otp__*` (lengths, expiry, limits), `Jwt__SigningKey` (≥32 bytes), `Jwt__AccessTokenMinutes`, `Jwt__RefreshTokenDays`, `Jwt__SessionDays`, `Security__HashingKey` (≥32 bytes), `AuthCookies__Secure`.
Startup fails if either key is shorter than 32 bytes.

## First administrator

There is no default account. Set `Seed__AdminMobile` (and optionally `Seed__AdminName`); on migrate/start that user is created (if needed) and granted `SYSTEM_ADMIN` (audited as `user.system-roles.bootstrap`). They then sign in with OTP.
