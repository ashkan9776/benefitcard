# Deployment

## Local development (fastest loop)

Prerequisites: .NET SDK 10, Node 22+, Docker.

```bash
# 1. SQL Server
docker run -d --name benefitcard-sql -e ACCEPT_EULA=Y -e 'MSSQL_SA_PASSWORD=Dev_Passw0rd!2026' \
  -e MSSQL_PID=Developer -p 14333:1433 mcr.microsoft.com/mssql/server:2022-latest

# 2. API (Development: migrates, seeds reference data, admin 09120000000 and demo data; mock SMS)
cd backend
dotnet run --project src/BenefitCard.Api            # http://localhost:5080, Swagger at /swagger

# 3. Web
cd ../frontend/benefit-card-web
npm ci && npm run dev                                # http://localhost:3000 (proxies /api to :5080)
# production build locally: npm run build && BACKEND_URL=http://localhost:5080 npm start
```

Sign in with `09120000000` (admin), `09120000001` (company owner), `09120000010` (two companies), `09120000100` (employee).
The OTP appears in the API console (`[MOCK SMS]`) and at `http://localhost:5080/api/v1/dev/sms-outbox?mobile=…`.

`appsettings.Development.json` contains **development-only** keys and the local container password; they are not used in any other environment.

## Local full stack in containers

> **Status: not runnable yet.** The frontend container image was deferred, so the `web` service in both compose files has no Dockerfile to build. The API image (`backend/Dockerfile`) is built and was verified in Production mode. Add `frontend/benefit-card-web/Dockerfile` (Next.js standalone output, non-root) before using the commands below.

```bash
cp .env.example .env        # set MSSQL_SA_PASSWORD, JWT_SIGNING_KEY, HASHING_KEY (openssl rand -base64 48)
docker compose up --build   # http://localhost:8080
```

Services: `sqlserver` → `migrator` (one-shot `--migrate --seed-demo`) → `api` → `web` → `nginx`.
On hosts where container builds cannot reach the network on the default bridge, build with `docker build --network host …`.

## Production

```bash
cp .env.example .env.production     # fill every value; SMS_PROVIDER must be a real adapter
mkdir -p deploy/certs && cp fullchain.pem privkey.pem deploy/certs/
docker compose -f docker-compose.production.yml --env-file .env.production up -d --build
```

Checklist (blocking items first):

1. **SMS**: `SMS_PROVIDER=BatabJam` plus the six `BATABJAM_*` values (see `.env.example`, INTEGRATIONS.md). The API host must be able to reach the relay
   (an Iranian route — not through a foreign VPN). **First-send check:** sign in once with a real staff mobile and confirm the OTP arrives; if it does not,
   the SMS history page (پیامک ← تاریخچه) shows the Batab Jam status code and its meaning on the failed row.
2. Strong unique `JWT_SIGNING_KEY` and `HASHING_KEY` (≥32 bytes). Rotating `HASHING_KEY` invalidates outstanding OTPs only; rotating `JWT_SIGNING_KEY` forces re-login via refresh.
3. Dedicated SQL login with `db_datareader`, `db_datawriter`, `EXECUTE` and DDL only for the migrator (or run migrations with an elevated login and the app with a restricted one). Do not run the app as `sa`.
4. SQL Server licence (`MSSQL_PID`) or a managed SQL Server — set `DB_CONNECTION_STRING`.
5. TLS certificates; `AuthCookies__Secure=true` (default in Production).
6. `Seed__AdminMobile` for the first administrator, then remove it.
7. QuestPDF licence tier (`QUESTPDF_LICENSE`).
8. Nginx `ReverseProxy__KnownNetworks` matches the Docker network so client IPs (used for throttling and audit) are correct.

Migrations run in the `migrator` service before `api` starts (`dotnet BenefitCard.Api.dll --migrate`). For zero-downtime upgrades keep migrations backward compatible (expand → deploy → contract).

### Scaling

The API is stateless except for: per-instance ASP.NET rate limiter (DB-backed OTP limits are global) and Hangfire servers (safe to run in every instance — Hangfire coordinates through SQL). Before scaling out, move rate limiting to Redis or the edge.

## Logging and monitoring

* Serilog → stdout as compact JSON (`RenderedCompactJsonFormatter`), enriched with `RequestId`; ship container logs to your log stack (Loki/ELK/Seq).
* Every response has `X-Request-Id`; the same id is in logs and audit rows.
* Health: `/health/live` (process) and `/health/ready` (database) — container `HEALTHCHECK` uses `live`; Nginx restricts `/health` in production.
* Alert on: 5xx rate, `auth.login.blocked`/`auth.otp.throttled` spikes, `auth.refresh.reuse-detected`, SMS `Failed` count, Hangfire failed jobs (table `hangfire.State`).

## Backup and restore

```bash
# full backup (inside the SQL container; the production compose mounts ./deploy/backups)
docker compose -f docker-compose.production.yml exec sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" \
  -Q "BACKUP DATABASE [BenefitCard] TO DISK = N'/var/opt/mssql/backups/BenefitCard_$(date +%F).bak' WITH COMPRESSION, CHECKSUM, INIT"

# restore
docker compose -f docker-compose.production.yml stop api
docker compose -f docker-compose.production.yml exec sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" \
  -Q "RESTORE DATABASE [BenefitCard] FROM DISK = N'/var/opt/mssql/backups/BenefitCard_2026-11-29.bak' WITH REPLACE, CHECKSUM"
docker compose -f docker-compose.production.yml start api
```

Recommended: full daily + transaction-log every 15 min (set recovery model FULL), copies off-host and encrypted, a monthly restore drill. Audit logs are append-only by trigger; restoring an older backup is the only way history can "change" — keep backups immutable.
