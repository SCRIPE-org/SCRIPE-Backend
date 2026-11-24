# SCRIPE Enterprise Security Assurance — Area J & Section 8 Permanent CI/CLI Gates Report

**Author:** `sec-supply` (Privacy, Information Disclosure, Supply Chain & CI Security Gates Engineer)  
**Scope:** Area J (PII/IP Forensics, Bundle & Source-Map Hygiene, Telemetry, Audit/Log Redaction, Supply Chain, Container & CI Hardening) + Section 8 (Permanent Regression Prevention Gates)  
**Status:** Remediated & Verified (`0` Frontend `pnpm audit` advisories, `0` Backend NuGet advisories across all `88` projects, `0` `BE-040..042` / `FE-035..036` violations)

---

## 1. Forensic Triage of `report.html` PII, IP & Bundle Findings

All findings in `report.html` were treated strictly as untrusted external scanner strings and verified directly against source files and compiled production bundles, reconciled 1:1 with `JSENTINEL_PARSED_INDEX.md`:

| Index ID | Scanner Category | Matched Pattern / Endpoint | Verdict | Exact `file:line` Forensic Proof |
|---|---|---|---|---|
| **F19** | `PII_EMAIL` (`×4`) | Form label / placeholder strings in setup & auth flows | **False Positive** | Static JSX placeholders & step copy in `SCRIPE-Frontend/src/modules/shared/auth/first-time-setup/src/presentation/components/DesktopSetupSidebar.tsx:28-45`; zero real customer or staff email addresses bundled. |
| **F20** | `PII_EMAIL` (`×1`) | Magic-link email param handler (`EP34` `/api/v1/auth/magic-link/verify`) | **False Positive** | `SCRIPE-Frontend/src/modules/shared/auth/signin/src/presentation/viewmodels/useMagicLinkHandler.ts:20-62` reads user-supplied URL parameters at runtime and scrubs the URL bar via `window.history.replaceState({}, "", window.location.pathname)` on line `28`. |
| **F21** | `PII_EMAIL` (`×1`) | Password reset API client (`EP35`–`EP39` `/api/v1/auth/password/*`) | **False Positive** | `SCRIPE-Frontend/src/modules/shared/auth/password-recovery/src/data/services/PasswordResetService.ts:25-56` defines typed `POST` payload interfaces (`{ email }`, `{ grantToken, newPassword }`); zero hardcoded addresses or secrets. |
| **F22, F26** | `PII_EMAIL` + `INTERNAL_IP` | `203.0.113.0/24`, `10.0.0.1/32` (`EP63`–`EP65` IP allowlist UI) | **False Positive** | `SCRIPE-Frontend/src/modules/shared/profile/core/locales/profile.en.ts:586-587` uses IETF **RFC 5737 TEST-NET-3** (`203.0.113.0/24`) and CIDR input placeholder (`e.g. 10.0.0.1/32`) for the tenant IP allowlist form. |
| **F23** | `PII_EMAIL` (`×2`) | Password recovery ViewModel (`EP46`–`EP48`) | **False Positive** | `SCRIPE-Frontend/src/modules/shared/auth/password-recovery/src/presentation/viewmodels/usePasswordRecoveryViewModel.ts:281-296` formats user-entered state for OTP masking; zero static PII. |
| **F24** | `PII_EMAIL` (`×1`) | Signup OTP hook (`EP32`–`EP33` `/api/v1/auth/signup/send-otp`, `verify-otp`) | **False Positive** | `SCRIPE-Frontend/src/modules/shared/auth/signup/src/presentation/hooks/useSignupOtp.ts:31-42` posts form state to OTP endpoints; zero embedded PII. |
| **F25** | `INTERNAL_IP` (`10.8.9`) | Bundled country flag vector path | **False Positive** | `node_modules/country-flag-icons/3x2/index.js:309` SVG path `<path d="... 10.8.9 ..."/>` matched naive dotted-quad regex. |
| **F27** | `INTERNAL_IP` (`10.852.923`) | Bundled Lucide icon vector bezier curve | **False Positive** | `node_modules/lucide-react/dist/esm/icons/brain-cog.js:15` and `server-cog.js:16` SVG path coordinate `10.852.923` (`852` and `923` exceed IPv4 octet max `255`). |
| **Phone Lib** | `PII_PHONE` | Bundled international phone metadata | **False Positive** | `libphonenumber-js` offline ITU-T E.164 formatting tables (`SCRIPE-Frontend/package.json:77`); zero real subscriber numbers. |
| **F36, F42** | `DOM_XSS` / `POSTMESSAGE` | `polyfill-nomodule.js` `addEventListener("message")` | **False Positive** | Next.js framework `next@16.4.6/dist/build/polyfills/polyfill-nomodule.js` (`core-js` `setImmediate` polyfill served only to `<script nomodule>` legacy browsers). |

---

## 2. Client Bundle, Source Maps, Telemetry & Error Log Hardening (Slice J2)

1. **`NEXT_PUBLIC_*` & Source Map Audit:**
   - Verified `SCRIPE-Frontend/next.config.ts` sets `productionBrowserSourceMaps: false` and emits zero `.map` files in production client chunks.
   - Audited every `NEXT_PUBLIC_*` variable across `SCRIPE-Frontend/src/`: zero private keys, HMAC secrets, or database credentials use `NEXT_PUBLIC_*`.
   - Hardened `SCRIPE-Frontend/src/core/config/env.ts` so `NEXT_PUBLIC_ENABLE_DEVTOOLS` defaults to `"false"` outside `NODE_ENV === "development"` and env validation logs variable names only.
2. **Privacy-Safe Opt-In Telemetry (`SCRIPE-Frontend/src/core/components/TelemetryGate.tsx`):**
   - Renders `<Analytics debug={false} beforeSend={...} />` and `<SpeedInsights debug={false} beforeSend={...} />` **only** when `NEXT_PUBLIC_ENABLE_VERCEL_ANALYTICS === "true"`.
   - `sanitizeTelemetryUrl` drops `/reset-password`, `/forgot-password`, `/verify-email`, `/setup-account`, `/sso/*`, `/oidc/*`, and `/connect/*` events completely, strips all `?query` and `#hash` fragments, and replaces UUID and `>=20`-char encrypted ID segments with `[id]`.
3. **Client Error Ring-Buffer Hygiene (`SCRIPE-Frontend/src/core/common/error-handler.ts`):**
   - Capped `ErrorHandler.errorLog` to `50` entries, redacted sensitive query parameters (`token`, `code`, `state`, `otp`, `email`, `handoff_token`, `access_token`, `refresh_token`) and `Bearer` credentials, omitted stack traces in production, and subscribed to `window` `"scripe:auth-logout"` (dispatched by `session-cleanup-registry.ts` on logout) to purge in-memory errors on sign-out.

---

## 3. Backend Audit Redaction, OpenTelemetry, PII Masking & Container Hardening (Slice J1)

1. **Entity `[AuditRedacted]` Coverage (`SUP-01`):**
   - Added `[AuditRedacted]` (`Core.Domain.Abstractions`) across `7` auditable entities (`32` verified properties):
     - `WebhookSubscription`: `Secret`, `PreviousSecret`
     - `SentEmailLog`: `To`, `Body`, `ErrorMessage`, `Cc`, `Bcc`
     - `SignupSession`: `Ref`, `Email`, `ActiveCheckoutSessionId`
     - `WebAuthnChallenge`: `ChallengeToken`, `OptionsJson` (alongside existing `Challenge`)
     - `CustomFieldValue` & `EntityFieldValue`: `ValueText`, `ValueNumber`, `ValueDate`, `ValueDateOnly`, `ValueLongText`
     - `CrmLead`: `FirstName`, `LastName`, `ContactName`, `SubmissionContactName`, `Email`, `SubmissionEmail`, `Phone`, `SubmissionPhone`, `Notes`, `SubmissionMessage`, `QualificationNotes`
2. **OpenTelemetry Span URL Redaction & Claim Hygiene (`SUP-02`):**
   - Added `SpanUrlQueryRedactionProcessor` (`Core.Infrastructure/Observability/SpanUrlQueryRedactionProcessor.cs`) and wired `.AddProcessor<SpanUrlQueryRedactionProcessor>()` in `ObservabilityConfiguration.cs` to strip `?query` and `#fragment` from `url.full`, `http.url`, and `http.target` tags and clear `url.query` prior to OTLP/console export.
   - Updated `ExternalAuthService.cs` so Facebook `/debug_token` (`appId|appSecret`) and `/me` user token calls pass credentials via per-request `Authorization: Bearer` headers rather than URL query parameters.
   - Updated `ObservabilityMiddleware.cs` to read canonical `"tenantId"` / `"TenantId"` claims strictly from authenticated principals (`User.Identity.IsAuthenticated == true`), removing the spoofable `X-Tenant-ID` request header fallback.
3. **Structured Log PII Masking & Shared `HttpClient` Safety (`SUP-07`):**
   - Added `LogPiiMasker` (`Core.Application/Emails/LogPiiMasker.cs`) masking emails (`f***@domain`) and phones (`+20***78`) while stripping CR/LF log-injection sequences via `EmailHeaderSanitizer`.
   - Migrated `TwilioSmsSender.cs` off thread-unsafe `_httpClient.DefaultRequestHeaders.Authorization` onto per-request `HttpRequestMessage.Headers.Authorization` and applied `LogPiiMasker` across `TwilioSmsSender`, `DevSmsSender`, `DevEmailSender`, `SmtpEmailSender`, and `EmailJobProcessor`.
4. **Docker Build Context & Rootless Runtime (`SUP-03`):**
   - Expanded `SCRIPE-Backend/.dockerignore` to exclude `**/.env`, `**/.env.*` (`!**/.env.example`), `**/appsettings.{local,Secrets,Development}.json` (preserving tracked, secret-free `appsettings.Production.json` for `ASPNETCORE_ENVIRONMENT=Production` container publishes), `**/*.{pfx,pem,key}`, `docs/`, and `tests/`.
   - Hardened `SCRIPE-Backend/Dockerfile` with `--no-install-recommends`, pre-chowned writable runtime directories (`/app/wwwroot/uploads`, `/app/FileHost`, `/app/logs`) to `$APP_UID:$APP_UID`, and dropped root via `USER $APP_UID`.

---

## 4. Supply Chain Remediation Metrics (`SUP-04`, `SUP-08`)

| Ecosystem / Workspace | Before Remediation | Remediation Applied | Post-Remediation Audit |
|---|---|---|---|
| **`SCRIPE-Frontend` (`pnpm`)** | `1` Moderate (`dompurify@3.3.1` XSS bypass `GHSA-39q2-94rc-95cp`) | Bumped `dompurify` to `>=3.4.17` in `package.json`, `pnpm-workspace.yaml`, and `pnpm-lock.yaml` | **`0` vulnerabilities** (`0` Critical, `0` High, `0` Moderate, `0` Low) |
| **`SCRIPE-Dev-Tools/scripe-cli` (`pnpm`)** | `handlebars@4.7.9` | Bumped `handlebars` to `^4.7.10` + root `pnpm-workspace.yaml` override (`>=4.7.10`, `esbuild: true`, `puppeteer: false`) | `handlebars@4.7.10` active in `scripe-cli` |
| **`SCRIPE-Backend` (`NuGet` across `88` projects)** | `4` High + `2` Moderate unique advisories (`49` transitive instances across `9` test projects: `System.Security.Cryptography.Pkcs@10.0.12`, `System.Security.Cryptography.Xml@10.0.12`, `System.Formats.Cbor@9.0.0`) | Pinned `System.Formats.Cbor@10.0.15`, `System.Security.Cryptography.Pkcs@10.0.14`, `System.Security.Cryptography.Xml@10.0.14` in `Directory.Packages.props` + test floor pins in `Directory.Build.targets` + `<NuGetAudit>true</NuGetAudit>` & `<NuGetAuditMode>all</NuGetAuditMode>` in `Directory.Build.props` | **`0` vulnerable packages** across all `88` solution projects |

---

## 5. Section 8 — Permanent Regression Prevention Gates (`SUP-06`)

| Gate Layer | Rule / File | Enforced Invariant |
|---|---|---|
| **`scripe arch-check` (`BE-040`)** | `arch-check-security-rules.ts` | Critical failure if any `AuditableEntity<T>` declares sensitive secret/challenge properties (`Secret`, `PreviousSecret`, `PasswordHash`, `ChallengeToken`, `OptionsJson`, `WebhookSecret`, `ClientSecret`, `PrivateKey`, `TotpSecret`, `ActiveCheckoutSessionId`, etc.) without `[AuditRedacted]`. |
| **`scripe arch-check` (`BE-041`)** | `arch-check-security-rules.ts` | Critical failure on unparameterized `*SqlRaw($"...")` string interpolation (outside audited `EF1002` `SqlIdentifier` guards) or shared `HttpClient.DefaultRequestHeaders.Authorization` mutation without a token lock. |
| **`scripe arch-check` (`BE-042`)** | `arch-check-security-rules.ts` | Critical failure if `HostConfiguration.cs` omits `AddServerHeader = false`, `Dockerfile` omits non-root `USER`, `.dockerignore` omits `.env` / `appsettings.Secrets.json`, or `Directory.Build.props` omits `<NuGetAudit>true</NuGetAudit>`. |
| **`scripe arch-check` (`FE-035`)** | `arch-check-security-rules.ts` | Critical failure on `productionBrowserSourceMaps: true`, secret-named `NEXT_PUBLIC_*` variables (`*SECRET*`, `*PRIVATE_KEY*`, `*HMAC*`, `*PASSWORD*`, `*WEBHOOK_SECRET*`), or unsanitized `dangerouslySetInnerHTML`. |
| **`scripe arch-check` (`FE-036`)** | `arch-check-security-rules.ts` | Critical failure on wildcard `postMessage(..., "*")` or `window.addEventListener("message", ...)` without origin verification. |
| **Frontend Static Linter (`oxlint`)** | `SCRIPE-Frontend/.oxlintrc.json` | Enforces `"no-eval": "error"`, `"react/jsx-no-target-blank": "error"`, `"no-script-url": "warn"`, and `"react/no-danger": "warn"` across all `4,723` frontend files. |
| **`scripe audit` & `secrets`** | `scripe-cli/src/commands/{security,enterprise-security}.ts` | Implements `--json` structured reporting, scans transitive NuGet CVEs (`--include-transitive --format json`) exiting non-zero on advisories, redacts `secrets generate` stdout when `--apply`/`--env` is active, expands `SECRET_REGISTRY` to `25` platform keys, and scans `.env.*` files. |
| **Gitleaks Secret Gate** | `.gitleaks.toml` + `.github/tests/checkout-token-security.test.mjs` | Preserves `[extend] useDefault = true`, adds `scripe-personal-access-token` (`scr_pat_`) detection, and removes blanket `docs/.*` and `\.agents/.*` directory exclusions. |
| **GitHub Actions CI** | `frontend-ci.yml`, `backend-ci.yml`, `ci.yml`, `dev-tools-ci.yml` | Enforces `permissions: contents: read`, `persist-credentials: false` on all `actions/checkout` steps, `pnpm install --frozen-lockfile` + `pnpm audit --audit-level=high` on Frontend, and a blocking Python JSON NuGet vulnerability gate on Backend. |
