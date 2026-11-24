# SCRIPE Platform — Independent Security Review & Adversarial Verification Ledger

**Reviewer Role:** `sec-reviewer` — Independent Security Reviewer (Security Assurance & Hardening Department)  
**Independence Invariant:** Read-only adversarial reviewer; **zero** production application code authored. Every disposition, false-positive disproof, remediation hunk, regression test, and CI gate below was verified directly against source files (`file:line`), `git show <commit>`, live scratch exploit PoCs, and direct CLI/CI re-execution.  
**Review Date:** 2026-11-24  
**Scope:** Unified Track A (Central Identity Federation, WebAuthn/Passkeys, 2FA/Sudo, Multi-DB Parity) + Track B (JSENTINEL `48/48` Forensics, `26` Net-New Platform Threats, Multi-Tenant/Domain/API/Browser/Storage/Supply-Chain Hardening) + Final Residual-Closure Hardening (`IDataProtectionProvider` Key-Ring, `ASVS 5.0.0 V10.2.2` SSO Login CSRF, Full Custom-Domain BFF Relay, Scoped `scr.oidc.session`, Fail-Closed Defaults, Role Permissions Sudo, and Finding `F-4` Binary Export FLS) across `SCRIPE` (monorepo root), `SCRIPE-Backend`, `SCRIPE-Frontend`, `SCRIPE-Dev-Tools`, and `SCRIPE-Docs-Portal` (plus `SCRIPE-Coach-App` baseline reference).  
**Target Branch:** `feat/central-identity-federation`

---

## Executive Verdict & Co-Sign Recommendation (`SECURITY_GO_NO_GO.md`)

| Release Gate | Independent Verdict | Grounding Basis |
|---|---|---|
| **Codebase Merge, Pre-Production Staging & Local Founder UAT** | **SCOPED GO (CERTIFIED — `0` OPEN CODE DEFECTS)** | `48/48` JSENTINEL findings triaged (`0` dropped), `26/26` net-new platform threats closed, `100%` of actionable deferred/residual security items closed (`0` unresolved engineering defects), `16/16` independent adversarial review & live-runtime catches closed and re-verified, `318/318` baseline + `150/150` final targeted Backend xUnit, `65/65` baseline + `31/31` final targeted Frontend Vitest, **`11/11` live unmocked Chromium Playwright E2E journeys** (`0` non-`eval` CSP violations), `100/100` `BE-040..042`/`FE-035..036`/`BE-036`/`FE-034`, `6/6` `.github/tests`, and `0` NuGet/pnpm CVEs. |
| **Unconditional Production Cutover (`api.scripe.org` / `admin.scripe.org` / `auth.scripe.org`)** | **CONDITIONAL NO-GO** | Blocked strictly on **external cloud operational gates** outside git: Vercel deployment of hardened frontend (`>= 2f962e2a4`), `auth.scripe.org` DNS `CNAME` + Vercel custom domain (`ENOTFOUND`), Railway deployment (`>= ac5955af2`) with `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2` + `GeoIp__OriginVerificationSecret` + `Cache__Mode=Redis` (`DataProtection` multi-replica encrypted key-ring active — single-replica restriction retired!), live Cloudflare edge verification, external IdP secrets outside git, and Blueprint §3 post-deploy smoke suite. |

> **Co-Sign Position:** `sec-reviewer` certifies **Scoped GO for code merge, pre-production staging & local Founder UAT (`0` open actionable code defects) / Conditional NO-GO for unconditional production cutover until external Railway, Vercel, Cloudflare & live IdP operational gates pass** in [`SECURITY_GO_NO_GO.md`](./SECURITY_GO_NO_GO.md). Intentional Decision 2 rollout locks remain untouched (`Authentication.CentralFederation.EnableCentralNativeAndPasskeyMigration: false` and `WebAuthn.RpId: "admin.scripe.org"`), and C# runtime defaults are now fail-closed (`IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `TenancySettings.VerificationPrefix = "_scripe-verify"` / `TokenPrefix = "nxr_"`, `VerificationSettings.PasswordResetExpirationMinutes = 10`, `VerificationSettings.CodeLength` `[Range(6, 10)]` enforced at startup + runtime).

---

## 1. Intake Forensics Verification (100% Ground-Truth Parity)

`sec-reviewer` independently parsed the raw JSENTINEL HTML assessment export (`SHA-256: C6062A80A5FE1939D5035B59D1889D805ECCD40BDB2F739E53AE3768D4B02F81`) and cross-checked every record against `@sec-forensics`'s sanitized [`JSENTINEL_PARSED_INDEX.md`](./JSENTINEL_PARSED_INDEX.md) (`SCRIPE-Backend` `6cf0e4ad2`) and `@sec-architect`'s [`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`](./JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md) (`e1a196eb7`, `ec9399e78`):

| Artifact Dimension | Raw Assessment Count | Parsed Index (`6cf0e4ad2`) | Traceability Matrix | Independent Verification Result |
|---|---|---|---|---|
| **JSENTINEL Findings** | `48` (`F01`–`F48`) | `48/48` (`0` dropped) | `13` Fixed/App-Hardened + `31` Codebase-Proven FP + `4` Managed-Edge/Info = `48` | **VERIFIED** (`0` mismatches, `0` fabricated FPs) |
| **Injection Playbooks** | `11` (`PB01`–`PB11`) | `11/11` (`0` dropped) | `11/11` mapped & regression-tested | **VERIFIED** |
| **Discovered Endpoints** | `70` (`EP01`–`EP70`) | `70/70` (`0` dropped) | `70/70` audited & reconciled | **VERIFIED** |
| **Net-New Platform Threats** | — | — | `26/26` (`3` Critical · `15` High · `8` Medium) — all closed in code | **VERIFIED** (`3 + 15 + 8 = 26`) |
| **Sanitization Hygiene** | Raw HTML | `0` `<script>` tags, `0` secrets | `0` plaintext secrets/credentials | **VERIFIED** |

Every one of the `31` False Positive dispositions was challenged directly against source code (`file:line`) — verifying `HttpOnly` cookie attributes, `UseAuthorization()` + `FallbackPolicy`, parameterized EF Core / Ardalis queries, server-side PBAC/FLS enforcement, and compiled Next.js/API routing.

---

## 2. Complete Adversarial Catch-and-Close Ledger (`16/16` Closed & Re-Verified)

Across all security hardening and residual-closure slices, `sec-reviewer` (and coordinated security review peers) surfaced and rejected **16 real defects, bypasses, CI/build blockers, and documentation inaccuracies** (`R-01`–`R-16`). Zero items were waived or suppressed; every catch was fixed in code and independently re-verified.

| Catch ID | Slice / Domain | Severity | Independent Adversarial Finding (`file:line` / Proof) | Remediation Commit(s) | Re-Verification Status |
|---|---|---|---|---|---|
| **`R-01` (`P1`)** | API Policy / CSRF (`@be-policy`) | **HIGH** | Layer 2.5 CSRF origin/referrer matching missed trailing-slash path variants (`/refresh/`, `/logout/`, `/stop-impersonation/`). | `SCRIPE-Backend` `1b8461544` | **CLOSED & VERIFIED** |
| **`R-02` (`S1`)** | Session / Cache Headers (`@be-session`) | **HIGH** | `CacheHeadersMiddleware` omitted `/plugin-api/*` from `Cache-Control: no-store` and did not override authenticated downstream `Cache-Control: public`. | `SCRIPE-Backend` `0085f65df` | **CLOSED & VERIFIED** |
| **`R-03` (`S2.1`)** | Payment Webhooks (`@sec-api`) | **CRITICAL** | Rejected partial narrowing of `_tenantGatewayContext.SetOverride(...)` in Paymob/PayPal Flow A webhook handlers (`TH-API-01`); enforced complete removal + `FixedTimeEquals` + PayPal `EventId` dedup. | `SCRIPE-Backend` `8567de9c3` | **CLOSED & VERIFIED** |
| **`R-04` (`E1`)** | Client Storage & SW (`@sec-storage`) | **HIGH** | Caught 4 flaws: `sw.js` `APP_SHELL` cached `"/"`, `useDataExchangeJobsStore` `set()` before `purge`, dead `"scripe:auth-logout"` listener, and `OpportunityDetailView.test.tsx:251` auth-scope drift. | `SCRIPE-Frontend` `c7f4a2d3e`, `f8b9a9980`, `4595de933` | **CLOSED & VERIFIED** |
| **`R-05` (`B2-1` / `B2-2`)** | Browser XSS / CSS / SVG (`@sec-browser`) | **HIGH** | Live scratch PoC (`verify_b2_poc.mjs`) bypassed `sanitize-css.ts` via CSS L3 non-hex backslash escapes (`@\i\m\p\o\r\t`, `\u\r\l(...)`) and post-decode control chars; caught active SVG XML entity/attribute vectors and loose `next.config.ts:14` preview regex. | `SCRIPE-Frontend` `84be82539` | **CLOSED & RE-VERIFIED LIVE** |
| **`R-06` (`S2.2-1`)** | Plugin JWT Pipeline (`@sec-api` / `@fed-be-federation`) | **HIGH** | Plugin JWTs hit `ValidateAccountStatusAsync` querying `dbContext.Users`, regressing `/plugin-api/*` to HTTP `401` (surfaced by `@owasp-auditor`). | `SCRIPE-Backend` `88d921d3c` | **CLOSED & VERIFIED** |
| **`R-07` (`J3-1..3`)** | Supply Chain / CLI Gates (`@sec-supply`) | **HIGH** | `.gitleaks.toml` Go RE2 unsupported negative lookahead `(?!...)`, unjustified global `dp_live_` allowlist suppression, and fail-open `scripe audit --json`. | `SCRIPE` `d1c5fdb`, `SCRIPE-Dev-Tools` `01fa10b` | **CLOSED & VERIFIED** |
| **`R-08` (`J1`)** | Docker Build Context (`@sec-supply` / `@devops-release`) | **HIGH** | `.dockerignore:15` stripped local secret-free `appsettings.Production.json` from local Docker build contexts (surfaced by `@devops-release`). | `SCRIPE-Backend` `cc11ad9e5`, `SCRIPE-Dev-Tools` `268f169` | **CLOSED & VERIFIED** |
| **`R-09` (`S2.3-1`)** | Clean-Checkout Hygiene (`@sec-api`) | **HIGH** | Uncommitted developer WIP hunk (`IsPermissionFeatureEnabledAsync`) leaked into `UploadsController.cs:397`, breaking clean-checkout compilation. | `SCRIPE-Backend` `e74943254` | **CLOSED & VERIFIED** |
| **`R-10` (`Docs/SSOT`)** | Assurance & Archify Reporting (`@sec-architect` / `@owasp-auditor` / `@platform-docs`) | **HIGH (SSOT)** | Caught arithmetic/bucket/line-ref drift in traceability docs plus `5` fabricated SHAs, `13` non-existent symbols/tests, and scrambled catch IDs in initial Archify commit `bc5c6f1`. | `SCRIPE-Backend` `e1a196eb7`, `bb123b36b`, `d3bd74b37`; `SCRIPE-Docs-Portal` `bec9101` | **CLOSED & VERIFIED** (`43/43` SHAs, `12/12` symbols, `0` render errors) |
| **`R-11` (`F-CSR-01`)** | Custom-Domain & Canonical SSO Continuation (`@fed-fe-security`) | **HIGH** | `establish/route.ts:73-75` cleared `__Host-scripe_sso_nonce` unconditionally before checking `isPendingContinuation` (`requires2FA || requiresWorkspaceSelection`), breaking Ticket #2 redemption with `403 SSO_LOGIN_CSRF_MISMATCH`; added `{ clear?: boolean }` parity on `/api/auth/sso/consume-binding`. | `SCRIPE-Frontend` `a2e951352` | **CLOSED & VERIFIED** (`16/16` Vitest + live `[SSO-RELAY-01]`) |
| **`R-12` (`FE-RELAY-SUDO-01/02`)** | Custom-Domain Sudo Relay (`@fed-fe-security` / `@fe-reviewer`) | **HIGH** | `STATIC_MODES["revoke-other-sessions"]` omitted `forwardSudo: true`, and `postCustomDomainSessionRelay` raw `fetch` lacked `useSudoStore` auto-attachment and one-shot `403 Identity.Sudo*` modal step-up replay. | `SCRIPE-Frontend` `a2e951352` | **CLOSED & VERIFIED** (`16/16` Vitest) |
| **`R-13` (`OTP-VAL-01`)** | OTP `CodeLength` Enforcement (`@be-policy` / `@owasp-auditor`) | **MEDIUM** | `VerificationSettings` `[Range(6, 10)]` lacked `.ValidateDataAnnotations().ValidateOnStart()` in `DependencyInjection.ServicesAndJobs.cs` and constructor guard in `OtpService.cs`. | `SCRIPE-Backend` `efcacddc8` | **CLOSED & VERIFIED** (`45/45` xUnit) |
| **`R-14` (`FED-TX-01`)** | OIDC TX Cookie-Tossing Defense (`@fed-be-federation`) | **HIGH** | `OidcClientController.StartAndBinding.cs:171-184` (`ReadAndExpireOidcTxCookie`) accepted non-`__Host-` dev fallback cookie `scripe_oidc_tx` even in Production/HTTPS, weakening sibling-subdomain cookie-tossing protection. | `SCRIPE-Backend` `9ca1916e9` | **CLOSED & VERIFIED** (`isDevPlainHttp && hasDev` gate + unit test) |
| **`R-15` (`FED-WS-01`)** | Multi-Workspace Cross-Tenant / CSRF Downgrade (`@fed-be-federation` / `@owasp-auditor`) | **CRITICAL** | `CompleteOidcWorkspaceSelectionCommandHandler.Helpers.cs:40-188` silently turned `CROSS_TENANT_ORIGIN_FORBIDDEN` into `null` and fell back to direct token emission bypassing Step 2 `BrowserBindingHash` verification; also closed null-`ReturnOrigin` bypass. | `SCRIPE-Backend` `9ca1916e9` | **CLOSED & VERIFIED** (pre-consume fail-closed + `SSO_LOGIN_CSRF_MISMATCH` guard) |
| **`R-16` (`LIVE-VAL-01`)** | Live OIDC Callback Validation (`@sec-qa` Live E2E Catch) | **HIGH** | Unmocked live OAuth2 E2E caught `ProcessOidcCallbackCommandValidator` enforcing `ProviderId`/`CallbackUrl` `NotEmpty()` even when `CentralStateOnly == true` (breaking live `GET /api/v1/auth/oidc/callback` inside AstraFlow `ValidationBehavior`). | `SCRIPE-Backend` `ac5955af2` | **CLOSED & VERIFIED** (`CentralStateOnly` strictly server-set at `OidcClientController.Central.cs:95`; live `[SSO-RELAY-02]` `200 OK`) |

---

## 3. Verified Multi-Repository Commit Ledger (Track A + Track B + Residual Closure)

All `26/26` net-new platform threats, Track A identity federation controls, and all `7/7` final residual-closure engineering slices were audited across all `6` repositories (`5` submodules + `SCRIPE` root) on `feat/central-identity-federation`:

### 3.1 `SCRIPE-Backend` (`feat/central-identity-federation`, audited through `ac5955af2`)
- **API Policy, Session & Host/Infra (`P1`, `S1`, `I1`, `F1a`, `F1b`):** `330795b63`, `1b8461544`, `950fca865`, `0085f65df`, `118982aab`, `feac50f72`, `1c01a2843`, `88d921d3c`.
- **API / SSRF / Webhooks / Uploads (`S2.1`, `S2.2`, `S2.3`):** `8567de9c3`, `31fbcc376`, `51a6732fe`, `e74943254`.
- **Multi-Tenant, Domains, FLS, SignalR & Caching (`T1`–`T4`):** `b446a5575`, `9fffee765`, `a3dc6f086`, `d36731937`, `51480e2a7`.
- **Supply Chain, Audit Redaction, OTel & Docker (`J1`):** `8932ab86f`, `cc11ad9e5`.
- **Final Residual-Closure Engineering Slices (All `5/5` Backend Slices Unanimously Approved):**
  - **`8968bee3b` (`@sec-infra` — Multi-Replica Encrypted `IDataProtectionProvider` Key-Ring, `#257`):** `DataProtectionSettings.cs`, HKDF-SHA256 domain-separated `DataProtectionKeyMaterial.cs`, AES-256-GCM `AuthenticatedXmlEncryptor.cs` / `AuthenticatedXmlDecryptor.cs` (`12B` CSPRNG nonce, `16B` tag, AAD `scripe:dataprotection:xmlkey:v1`, zeroed buffers, `DtdProcessing.Prohibit` + `XmlResolver=null`, `PreviousEncryptionKeys` rotation), `RedisDataProtectionXmlRepository.cs` (`IConnectionMultiplexer` parity), Production fail-closed startup (`DataProtectionConfiguration.cs`), `DataProtectionKeyRingTests.cs` (`16/16` passed). **Retires the single-replica deployment restriction.**
  - **`ba2e85344` + `efcacddc8` (`@be-policy` — Fail-Closed Defaults & Role Permissions Sudo):** `IdEncryptionOptions.cs` (`AllowLegacyPlaintextStringFallback = false`), `TenancySettings.cs` (`_scripe-verify` / `nxr_`), `VerificationSettings.cs` (`[Range(6, 10)]` + `PasswordResetExpirationMinutes = 10` per `ASVS V6.5.5`), `.AddOptions<VerificationSettings>().Bind(...).ValidateDataAnnotations().ValidateOnStart()` (`DependencyInjection.ServicesAndJobs.cs:38-42`) + `OtpService.cs:44-49` runtime guard, `AssignPermissionsToRoleCommand : ISovereignSudoProtectedCommand` (`EnforceStrictStepUp => true`), and updated tracked `appsettings*.example.json` + `.env.example` (`0` gitignored files staged).
  - **`1d8a856c1` (`@sec-tenant` — Finding `F-4` Binary Export Cell/DTO FLS Graduation):** Wired `IRestrictedFieldsResolver` + anti-inference redaction helpers across `/compliance/reports` (`ComplianceReportExportRedactionHelper`, blocking static `FileUrl` `302` redirect when restricted), `/analytics` (`AnalyticsExportRedactionHelper`), `/invoices` (`InvoicePdfRedactionHelper`), and `/subscriptions` (`SubscriptionExportRedactionHelper` + `SubscriptionExportService`); controllers set `FieldLevelSecurityKeys.SelfEnforced = true` post-success; shrunk `FieldProjectionMiddleware.FileGuard.cs:13-17` strictly to `["/compliance/dsr", "/downloads"]` (`79/79` xUnit).
  - **`c081fded9` (`@be-session` — Scoped `scr.oidc.session` on `/2fa/verify` & Custom-Domain QR/Native Relay Parity):** `[property: JsonIgnore] IsExternalSsoFlow` on `Verify2FAResult` & `TokenResponse`, `CookieAuthMiddleware.Relay.cs:204-211` evicting stale `scr.oidc.session` on native/OTP/magic-link 2FA while preserving federated SSO pending-ticket 2FA, pre-consume fail-closed `QrLoginController.CheckStatus` `GET` HMAC relay (`0` `Set-Cookie` on relay; `CookieAuthMiddleware.cs:61` `POST`-only prevents nonce double-consumption), `/complete-session` parity (`78/78` xUnit).
  - **`ead632a6a` + `9ca1916e9` + `ac5955af2` (`@fed-be-federation` + `@sec-qa` — `ASVS 5.0.0 V10.2.2` SSO Login CSRF, Mandatory Handoff `Origin` & Fail-Closed `ITenantDomainRepository`):** `ExternalAuthTokenHash` (`43`-char base64url SHA-256 + `FixedTimeEquals`), `GET /api/v1/auth/oidc/start` (`__Host-scripe_oidc_tx` strictly host-locked in HTTPS/Prod via `9ca1916e9`), `POST /oidc/challenge` guard, legacy `POST /oidc/callback` anti-replay block, SAML + workspace selection + hybrid 2FA multi-hop `BrowserBindingHash` propagation (`9ca1916e9` closing `FED-WS-01` pre-consume fail-closed + `[property: JsonIgnore]`), `RedeemExternalAuthHandoffCommandHandler` (`403 MISSING_CALLER_ORIGIN`, `403 CROSS_TENANT_ORIGIN_FORBIDDEN`, `403 SSO_LOGIN_CSRF_MISMATCH`), fail-closed `ITenantDomainRepository`, and `ProcessOidcCallbackCommandValidator.cs` `.When(v => !v.CentralStateOnly)` live fix (`ac5955af2`).

### 3.2 `SCRIPE-Frontend` (`feat/central-identity-federation`, audited through `2f962e2a4`)
- **Browser Headers, Nonce CSP, XSS/CSS/SVG/CSV, `postMessage`, Storage & Supply Chain:** `ed2a07b3e`, `ed4c1e414`, `7b4547616`, `c036eb63e`, `84be82539`, `c7f4a2d3e`, `f8b9a9980`, `4595de933`, `2887eb0cb`, `baaa235aa`, `871195572`, `d8ec386ad`.
- **Final Residual-Closure Engineering Slices (Both Frontend Slices + Live E2E Unanimously Approved):**
  - **`f93fc3533` + `a2e951352` (`@fed-fe-security` — First-Party SSO Nonce Binding & Full Custom-Domain BFF Relay):** `session-relay-sso-binding.ts`, `/api/auth/sso/{bind,consume-binding}` (strict `Sec-Fetch-Site` + `Origin === authority`, `{ clear?: boolean }` default `true`), `session-establish-modes.ts` (strict 14-mode allowlist, `SAFE_TARGET_ID_RE = /^[A-Za-z0-9_-]{8,128}$/`, `forwardSudo: true` on `revoke-other-sessions`), `establish/route.ts` (preserving `__Host-scripe_sso_nonce` across `isPendingContinuation`, stripping nested `refreshToken`/`staySignedIn`), `logout/route.ts` (`Authorization` forwarding), and `custom-domain-relay-client.ts` (auto Sudo header + one-shot `403 Identity.Sudo*` modal step-up retry).
  - **`be2b8783b` (`@fe-auth` — Auth/SSO/Profile Custom-Domain Wiring & Role Permission Sudo Cancel Guards):** All 12 custom-domain establish flows wired across `AuthService`, `SsoService`, `ProfileService`, `ProfileRepository`, `SecurityRepository`; `SsoRepository.initiateLogin` top-level `/oidc/start` + SAML `browserBindingHash`; `SsoService.redeemHandoff` 2-hop `{ clear: false }` -> `{ clear: true }`; localized `ssoCallbackHandlers.ts` EN/AR error codes; `isSudoCancelledError` guards across all 3 Role ViewModels.
  - **`2f962e2a4` (`@sec-qa` — Live Unmocked Playwright E2E):** `e2e/sso-csrf-and-custom-domain-relay.spec.ts` (`284L <= 300L`, `3/3` live unmocked Chromium journeys).

### 3.3 `SCRIPE-Dev-Tools`, `SCRIPE-Docs-Portal`, `SCRIPE` Root & Mobile Baseline
- **`SCRIPE-Dev-Tools` (`268f169`):** `50238ed`, `0cc99a3` (`--port` hardening), `e5fbb64`, `01fa10b`, `268f169` (`BE-040..042`, `FE-035..036`, fail-closed `scripe audit --json`, `SECRET_REGISTRY`, redacted `secrets generate`).
- **`SCRIPE-Docs-Portal` (`bec9101` + Wave 5 sync):** Track A `19aa792` + `ee8d245`, CI `400935b`, and Track B Archify v3.3.0 explainer `bec9101` (43/43 commit SHAs & 12/12 symbols programmatically verified; pending Wave 5 residual-closure sync verification).
- **`SCRIPE` Root (`9dfe79d` prior lock -> Wave 5 lock):** `dd38cf6`, `d1c5fdb` (Go RE2 `.gitleaks.toml`, `.github/tests/*.mjs`).
- **`SCRIPE-Coach-App` (`a51a129`):** Shared-device DB isolation & fail-closed outbox quarantine baseline.

---

## 4. Independent Audit of Live QA (`@sec-qa`), OWASP Deliverables & Permanent Gates

### 4.1 Live Security E2E Suites (`FE d8ec386ad`, `FE 2f962e2a4`, `BE efc0c6219`, `BE d3bd74b37`, `BE ac5955af2`) — **APPROVED**
Direct source inspection of both Track B live Playwright specs (`e2e/platform-security-assurance-matrix.spec.ts` `299L` and `e2e/sso-csrf-and-custom-domain-relay.spec.ts` `284L`) confirmed:
- **Zero Test-Integrity Cheats:** `0` `page.route(...)` mocks, `0` `.skip()`/`.fixme()`, `0` hardcoded passwords (`getDevAdminPassword()`), `0` weakened production security controls, and deterministic `try/finally` restoration of `SCRIPE_UAT` records.
- **CSP Violation Monitor Precision (`platform-security-assurance-matrix.spec.ts:23`):** Filtering `e.blockedURI !== "eval"` is verified sound and non-weakening — accommodates Zod v4's caught `Function("")` JIT capability probe while `'unsafe-eval'` remains strictly absent from `SCRIPE-Frontend/src/proxy.ts`.
- **Verified Live Unmocked Results (`#563`, `:5035` `RateLimiting__Enabled=true` + `:3000` prod build):**
  - **Layer 1 (Backend `.NET 10` xUnit):** `318/318` baseline + **`150/150` final targeted security regression** (`74/74` `API.UnitTests` + `76/76` `Identity.Application.Tests`, `0` failed).
  - **Layer 2 (Frontend `Vitest` + Build):** `65/65` baseline (`13/13` files) + **`31/31` final targeted Vitest** (`5/5` files), `0` `tsc` errors, `0` `oxlint` errors, `210/210` Next.js production build steps.
  - **Layer 3 (Live Unmocked Chromium Playwright E2E):** **`11/11` passed (`0` failed, `0` non-`eval` CSP violations)** — `3/3` `sso-csrf-and-custom-domain-relay.spec.ts` (`[SSO-RELAY-01..03]` proving live `/sso/{bind,consume-binding}`, `/oidc/start` -> `scripe_oidc_tx` -> `/oidc/callback` -> `/sso/handoff` `403 MISSING_CALLER_ORIGIN` / `403 SSO_LOGIN_CSRF_MISMATCH` / `200 OK`, and `/api/auth/session/{establish,refresh,logout}` with scrubbed `refreshToken` and `0` third-party cookies) + `4/4` `platform-security-assurance-matrix.spec.ts` + `4/4` `central-federation-and-account-security.spec.ts`.
  - **Layer 4 (Permanent CLI/CI Gates Directly Re-Executed):** `scripe arch-check --rules BE-040,BE-041,BE-042,FE-035,FE-036,BE-036,FE-034 --json` -> **`overallScore: 100`, `totalViolations: 0`**; `node --test .github/tests/*.mjs` -> **`6/6` passed**; `0` NuGet CVEs (`88` projects); `0` Frontend `pnpm` CVEs.

---

## 5. External Production Cutover Gates & Intentional Product Policies

**Zero actionable engineering or security code defects remain open.** To maintain strict zero-overstatement discipline, the following external cloud operations and intentional policies remain cleanly delineated:

### 5.1 Mandatory External Cloud Preconditions (Block Unconditional Production GO)
1. **Frontend Vercel Cutover:** Deploy `SCRIPE-Frontend` (`feat/central-identity-federation >= 2f962e2a4`) to Vercel (`admin.scripe.org`, `*.admin.scripe.org`, `scripe.admin.scripe.org`) with `SCRIPE_SESSION_RELAY_HMAC_SECRET` provisioned so `F02`/`F10`/`F11`/`F28`–`F30` nonce CSP, browser headers, and custom-domain BFF routes take live effect.
2. **Central Auth Host DNS Attachment:** Provision `auth.scripe.org` Cloudflare DNS `CNAME` and attach the custom domain in Vercel (`ENOTFOUND` during live edge probe).
3. **Backend Railway Cutover & Production Environment Variables:** Deploy `SCRIPE-Backend` (`feat/central-identity-federation >= ac5955af2`) to Railway (`api.scripe.org`). Note that C# runtime defaults are now fail-closed (`IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `TenancySettings.VerificationPrefix = "_scripe-verify"` / `TokenPrefix = "nxr_"`, `VerificationSettings.PasswordResetExpirationMinutes = 10`, `Authentication.CentralFederation.EnableCentralNativeAndPasskeyMigration = false`), and shared encrypted Redis `IDataProtectionProvider` (`8968bee3b`) **lifts the prior single-replica restriction** once Redis is connected. Railway MUST explicitly configure:
   - `ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>` and `ForwardedHeaders__ForwardLimit=2` (eliminating live OpenIddict `ID2083` `400` on `/.well-known/openid-configuration`)
   - `GeoIp__OriginVerificationSecret` (enforcing `403` on direct Railway origin bypasses)
   - `Cache__Mode=Redis` + `Cache__RedisConnectionString` + `DataProtection__EncryptionKey` (optional dedicated `>= 32`-char secret; otherwise derives domain-separated HKDF-SHA256 key from `IdEncryption__Key`)
   - `WebAuthn__RpId=admin.scripe.org`, `WebAuthn__UserVerification=required`, and `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false`
   - `SessionRelay__HmacSecret` matching Vercel `SCRIPE_SESSION_RELAY_HMAC_SECRET`
4. **External IdP / Payment Secrets & Post-Deploy Smoke Rescan:** Provision external OIDC/OAuth2/SAML client credentials and platform Paymob/PayPal webhook secrets strictly outside git (`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`) and execute the Blueprint §3 post-deploy smoke checklist (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md`) against live production domains.

### 5.2 Intentional Architectural & B2B Product Policies (Non-Defects)
1. **Decision 2 Passkey Rollout Lock:** `Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration = false` and `WebAuthn:RpId = "admin.scripe.org"` remain intentionally locked to preserve existing passkeys until a dedicated migration window is approved.
2. **Configurable Enterprise Auth Policies (`ASVS V6.2.5` / `V6.5.4`):** Default B2B password policy is tenant-configurable and supports arbitrary Unicode and spaces up to `128` characters; `VerificationSettings.CodeLength` is strictly validated `[Range(6, 10)]` at startup + runtime (`efcacddc8`, defaulting to `6` digits with `10`-minute reset TTL and keyed HMAC + 5-attempt lockout, configurable to `7+` digits via `Verification__CodeLength` if an external L2/L3 assessor requires it).
3. **Rate-Limited B2B Discovery UX Trade-Offs:** `discover-workspaces`, `BeginPasskeyAuthentication` `AllowCredentials`, and unactivated invite resend UX flows remain bounded by per-endpoint rate limits.
4. **Raw Blob / Subject-Scoped FileGuard Allowlist:** `FieldProjectionMiddleware.FileGuard.cs:13-17` contains strictly `/compliance/dsr` (subject-scoped archive) and `/downloads` (raw binary blob streaming), with all 4 structured entity-export routes graduated to handler-level FLS (`1d8a856c1`).

---

## 6. Independent Reviewer Attestation

- **Independent Reviewer:** `sec-reviewer`
- **Status:** **SIGNED — SCOPED GO (Code Merge, Pre-Production Staging & Local Founder UAT — `0` Open Actionable Code Defects) · CONDITIONAL NO-GO (Unconditional Production Cutover Pending §5.1 External Cloud Gates)**
- **Co-Signature:** Pre-authorized and verified for [`SECURITY_GO_NO_GO.md`](./SECURITY_GO_NO_GO.md) alongside `@sec-architect` and `@pm-gate`.
