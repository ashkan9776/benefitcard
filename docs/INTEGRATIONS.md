# External Integrations

None of the external systems were specified, so each is a port in `BenefitCard.Application/Interfaces/Ports.cs` with safe adapters in `BenefitCard.Infrastructure`. **No credentials, endpoints or financial data were invented.**

| Port | Adapters available | Config key | Production status |
|---|---|---|---|
| `ISmsProvider` (`SendAsync`, `GetDeliveryStatusAsync`) | **`BatabJam`** (production), `Mock` (Development/Testing only), `Disabled` | `Sms__Provider`, `Sms__BatabJam__*` | implemented; **verified live 2026-11-30** |
| `ITransactionProvider` (`FetchSinceAsync`) | `None` (default), `Simulated` (Development only) | `Integrations__TransactionProvider` | needs the card processor's API |
| `IBalanceProvider` (`GetBalancesAsync`) | `None` (default), `Simulated` (Development only) | `Integrations__BalanceProvider` | needs the card processor's API, or a decision to keep an internal ledger |
| `ICardIssuerProvider` (`IssueAsync` → masked PAN + PAN) | `None` | (wired in `DependencyInjection`) | needs issuer API + PCI review |
| `IReportRenderer` | ClosedXML (Excel), QuestPDF (PDF) | `Reports__QuestPdfLicense` | confirm QuestPDF licence tier; Stimulsoft could be added as another renderer |

Startup **refuses** `Mock`/`Simulated` adapters outside Development/Testing, and unknown names.

## Batab Jam SMS panel (باتاب جم) — production adapter

Sources read in full: the Batab Jam web-service guide v1.5 (35 pages: GetCredit, GetDelivery, GetMessage, Send, SendOtp, voice methods and every status-code table),
the panel record (sender line, relay address, username/password, panel token), and the working integration in the Senik ERP
(`SenikBazargani/Hesabdari/BusinesLayer/Cls_SendSMS.cs`, panel type 11 "BatabJam With Static ip").

**How it connects.** Batab Jam only accepts calls from whitelisted IPs (status 35 "آی‌پی نامعتبر است"). The ERP therefore goes through the Senik relay that owns the
whitelisted static IP, and this adapter uses the identical protocol:

1. `POST {relay}/User/PanelLogin` — `{ "UserName", "Password" }` → `{ userId, accessToken }` (cached, re-login on 401/403)
2. `POST {relay}/SMS/Send` — header `Authorization: Bearer {accessToken}`, body
   `{ "ServerIpAddress": "<relay host:port>", "AccessToken": "<PanelToken>", "SenderNumber", "MessageBodies": [text], "RecipientNumbers": [mobile] }`
   (PascalCase, as the ERP sends it) → `{ messageId, statusCode, blackListCount }`.
   Accepted when `messageId > 0` and `statusCode ∈ {0,1,2}`; any other code is recorded on the SMS row with its Persian description (table 12 of the guide, plus relay code 66 = insufficient credit).

Recipient format: `Local` (`09…`, what the ERP sends through the relay — default) or `International` (`98…`, the format shown in the guide).
Message bodies are never logged. Delivery reports: the relay has no known delivery endpoint, so messages stay "Sent"
(the upstream `Messages/GetDelivery` exists but is not reachable through the relay).

**Configuration** (environment variables in production; `dotnet user-secrets` in development — already set on the development machine, outside the repo):

| Key | Meaning |
|---|---|
| `Sms__Provider` | `BatabJam` |
| `Sms__BatabJam__RelayBaseUrl` | `http://<relay ip>:<port>` (panel field ServerIpAddress) |
| `Sms__BatabJam__UserName`, `Sms__BatabJam__Password` | relay login (panel fields UserName / Password) |
| `Sms__BatabJam__PanelToken` | Batab Jam token (panel field PanelToken) |
| `Sms__BatabJam__SenderNumber` | sender line (panel field SendNo) |
| `Sms__BatabJam__RecipientFormat` | `Local` (default) or `International` |

Startup fails fast if any value is missing, and **refuses `BatabJam` while `DemoMode` is enabled** (demo users have invented numbers that may belong to real people).

To use the real panel in development: `dotnet user-secrets set "Sms:Provider" "BatabJam" -p src/BenefitCard.Api`, set `DemoMode:Enabled=false`,
and use a database without demo users (e.g. a fresh database name in `ConnectionStrings__Default`). Remove the override (`dotnet user-secrets remove "Sms:Provider" -p src/BenefitCard.Api`) to go back to the mock.

**Verified live (2026-11-30).** Isolated database, `Sms__Provider=BatabJam`, one real user: `request-otp` → relay login → `/SMS/Send` accepted
(Batab Jam messageId `73416377`, row status Sent) → the SMS arrived on the phone → `verify-otp` with the received code signed in successfully.
Recipient format `Local` (`09…`) works. The host must reach the relay **without a foreign VPN**; on a VPN machine, exclude the runtime
(e.g. ExpressVPN `sudo expressvpnctl set split-app bypass:<path to dotnet>`, run the API as `dotnet BenefitCard.Api.dll`, not via the app host).
Before the VPN route was fixed the failure was recorded cleanly on the SMS row ("عدم دسترسی به سرور پیامک") and login returned the generic response.

## Adding another SMS provider

1. Create `Infrastructure/Sms/<Name>SmsProvider.cs` implementing `ISmsProvider` (use `IHttpClientFactory`, timeouts, and map provider status codes to `SmsStatus`). Do not log message bodies (they contain OTP codes).
2. Add an options class bound from `Sms:<Name>` (API key, sender line, base URL) — values come from environment variables only.
3. Add a `case "<Name>":` to the provider `switch` in `Infrastructure/DependencyInjection.cs`.
4. Set `Sms__Provider=<Name>` and the credentials in the production environment.
5. Delivery reports: implement `GetDeliveryStatusAsync`; the `SmsDeliveryStatusJob` polls every 10 minutes.

## Adding a transaction / balance source

Implement `ITransactionProvider.FetchSinceAsync(since, activeSerials)` returning `ExternalTransaction(cardSerial, referenceNumber, amount, type, status, date, merchant)` — the sync job maps serials to cards, stamps company/holder at time of ingestion, and dedupes on `(Source, ReferenceNumber)`.
Implement `IBalanceProvider.GetBalancesAsync(serials)`. Set `IsSimulated = false`. If the processor identifies cards by PAN rather than by our serial, use the issuer adapter to store `CardNumberHash` and match on it.

## Demo mode

`DemoMode__Enabled=true` (Development only — refused in Production) seeds 3 companies, ~29 users, ~50 cards and ~360 transactions, all `Source = "demo-seed"`, `IsSimulated = true`, balances flagged simulated. Demo users sign in through the normal OTP flow (codes visible in the API log and at `/api/v1/dev/sms-outbox`).
