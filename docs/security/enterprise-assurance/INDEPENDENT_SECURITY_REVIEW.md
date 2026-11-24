# SCRIPE Platform — Independent Security Review & Adversarial Verification Ledger

**Reviewer Role:** `sec-reviewer` — Independent Security Reviewer (Security Assurance & Hardening Department)  
**Independence Invariant:** Read-only adversarial reviewer; **zero** production application code authored. Every disposition, false-positive disproof, remediation hunk, regression test, and CI gate below was verified directly against source files (`file:line`), `git show <commit>`, live scratch exploit PoCs, and direct CLI/CI re-execution.  
**Review Date:** 2026-11-24  
**Scope:** Unified Track A (Central Identity Federation, WebAuthn/Passkeys, 2FA/Sudo, Multi-DB Parity) + Track B (JSENTINEL `48/48` Forensics, `26` Net-New Platform Threats, Multi-Tenant/Domain/API/Browser/Storage/Supply-Chain Hardening) across `SCRIPE` (monorepo root), `SCRIPE-Backend`, `SCRIPE-Frontend`, `SCRIPE-Dev-Tools`, and `SCRIPE-Docs-Portal` (plus `SCRIPE-Coach-App` baseline reference).  
**Target Branch:** `feat/central-identity-federation`

---

## Executive Verdict & Co-Sign Recommendation (`SECURITY_GO_NO_GO.md`)

| Release Gate | Independent Verdict | Grounding Basis |
|---|---|---|
| **Codebase Merge, Pre-Production Staging & Local Founder UAT** | **SCOPED GO (CERTIFIED)** | `48/48` JSENTINEL findings triaged (`0` dropped), `26/26` net-new platform threats remediated across `5` repos, `10/10` adversarial reviewer catches closed and re-verified, `318/318` backend xUnit + `65/65` frontend Vitest + `8/8` live unmocked Chromium E2E + `100/100` `BE-040..042`/`FE-035..036` + `6/6` `.github/tests` + `0` NuGet/pnpm CVEs. |
| **Unconditional Production Cutover (`api.scripe.org` / `admin.scripe.org` / `auth.scripe.org`)** | **CONDITIONAL NO-GO** | Blocked strictly on **external cloud operational gates** outside git: Vercel deployment of hardened frontend, `auth.scripe.org` DNS `CNAME` + Vercel custom domain (`ENOTFOUND`), Railway deployment with `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2` (resolving live OpenIddict `ID2083` `400`) + `GeoIp__OriginVerificationSecret`, live Cloudflare edge verification, external IdP secrets outside git, and Blueprint §3 post-deploy smoke suite. |

> **Co-Sign Position:** `sec-reviewer` recommends **Scoped GO for code, pre-production & local UAT / Conditional NO-GO for unconditional production cutover until external Railway, Vercel, Cloudflare & live IdP gates pass** in [`SECURITY_GO_NO_GO.md`](./SECURITY_GO_NO_GO.md). Local production config guards remain untouched (`src/Host/API/appsettings.Production.json`: `:336` `_scripe-verify`, `:349` `EnableCentralNativeAndPasskeyMigration: false`, `:397` `AllowLegacyPlaintextStringFallback: false`, `:487` `RpId: "admin.scripe.org"`); because `SCRIPE-Backend/.gitignore:38` (`**/appsettings.*.json`) gitignores `appsettings.Production.json`, fresh Railway cloud builds MUST inject these exact values via Railway environment variables (§5.1 #3).

---

## 1. Phase S1 Intake Forensics Verification (100% Ground-Truth Parity)

`sec-reviewer` independently parsed the raw JSENTINEL HTML assessment export (`SHA-256: C6062A80A5FE1939D5035B59D1889D805ECCD40BDB2F739E53AE3768D4B02F81`) and cross-checked every record against `@sec-forensics`'s sanitized [`JSENTINEL_PARSED_INDEX.md`](./JSENTINEL_PARSED_INDEX.md) (`SCRIPE-Backend` `6cf0e4ad2`) and `@sec-architect`'s [`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`](./JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md) (`e1a196eb7`):

| Artifact Dimension | Raw Assessment Count | Parsed Index (`6cf0e4ad2`) | Traceability Matrix (`e1a196eb7`) | Independent Verification Result |
|---|---|---|---|---|
| **JSENTINEL Findings** | `48` (`F01`–`F48`) | `48/48` (`0` dropped) | `13` Confirmed/Drift/Hardening + `31` Codebase-Proven FP + `4` Managed-Edge/Info = `48` | **VERIFIED** (`0` mismatches, `0` fabricated FPs) |
| **Injection Playbooks** | `11` (`PB01`–`PB11`) | `11/11` (`0` dropped) | `11/11` mapped & regression-tested | **VERIFIED** |
| **Discovered Endpoints** | `70` (`EP01`–`EP70`) | `70/70` (`0` dropped) | `70/70` audited & reconciled | **VERIFIED** |
| **Net-New Platform Threats** | — | — | `26/26` (`3` Critical · `15` High · `8` Medium) — all closed in code | **VERIFIED** (`3 + 15 + 8 = 26`) |
| **Sanitization Hygiene** | Raw HTML | `0` `<script>` tags, `0` secrets | `0` plaintext secrets/credentials | **VERIFIED** |

Every one of the `31` False Positive dispositions was challenged directly against source code (`file:line`) — including verifying `scr_refresh_token` / `scr_access_token` `HttpOnly` cookie attributes, `UseAuthorization()` + `FallbackPolicy`, parameterized EF Core / Ardalis query execution, server-side permission checks, and compiled Next.js/API routing.

---

## 2. Adversarial Reviewer Catch-and-Close Ledger (Phases S1–S3)

During independent line-by-line review of all 9 specialists' slices and Phase S3 documentation, `sec-reviewer` (and coordinated security review peers) surfaced and rejected **10 real defects, bypasses, CI blockers, and documentation drift items** — including **all 7 Phase S2 catches**. Zero items were waived or suppressed; every single catch was fixed in code and independently re-verified.

| Catch ID | Slice / Domain | Severity | Independent Adversarial Finding (`file:line` / Proof) | Remediation Commit(s) | Re-Verification Status |
|---|---|---|---|---|---|
| **`R-01` (`P1`)** | API Policy / CSRF (`@be-policy`) | **HIGH** | Layer 2.5 CSRF origin/referrer matching missed trailing-slash path variants (`/refresh/`, `/logout/`, `/stop-impersonation/`), allowing cookie-consuming POST bypasses via trailing `/`. | `SCRIPE-Backend` `1b8461544` | **CLOSED & VERIFIED** (`git show 1b8461544` + `RateLimitingAndHostSecretHardeningTests`) |
| **`R-02` (`S1`)** | Session / Cache Headers (`@be-session`) | **HIGH** | `CacheHeadersMiddleware` omitted `/plugin-api/*` from `Cache-Control: no-store` and failed to override authenticated downstream responses emitting `Cache-Control: public`. | `SCRIPE-Backend` `0085f65df` | **CLOSED & VERIFIED** (`git show 0085f65df` + unit tests) |
| **`R-03` (`S2.1`)** | Payment Webhooks (`@sec-api`) | **CRITICAL** | Rejected partial narrowing of `_tenantGatewayContext.SetOverride(...)` in Paymob/PayPal Flow A webhook handlers (`TH-API-01`); enforced complete removal + `CryptographicOperations.FixedTimeEquals` + PayPal `EventId` dedup across `CANCELLED`/`SUSPENDED`. | `SCRIPE-Backend` `8567de9c3` | **CLOSED & VERIFIED** (`git show 8567de9c3`) |
| **`R-04` (`E1`)** | Client Storage & SW (`@sec-storage`) | **HIGH** | Caught 4 client-storage isolation flaws: (1) `public/sw.js` `APP_SHELL` still cached authenticated `"/"`; (2) `useDataExchangeJobsStore` called `set()` before `purge`; (3) `"scripe:auth-logout"` listener was unwired; (4) `OpportunityDetailView.test.tsx:251` drifted from authenticated session scope. | `SCRIPE-Frontend` `c7f4a2d3e`, `f8b9a9980`, `4595de933` | **CLOSED & VERIFIED** (`scripe-v3-static-only`, `session-cleanup-registry.ts`, `6/6` `OpportunityDetailView.test.tsx`) |
| **`R-05` (`B2-1` / `B2-2`)** | Browser XSS / CSS / SVG (`@sec-browser`) | **HIGH** | Live scratch PoC (`verify_b2_poc.mjs`) bypassed `sanitize-css.ts` via CSS L3 non-hex backslash escapes (`@\i\m\p\o\r\t`, `\u\r\l(...)`) and post-decode control characters; also caught active SVG XML entity/attribute vectors in `sanitizeImageSrc` and loose preview-route header regex in `next.config.ts:14`. | `SCRIPE-Frontend` `84be82539` | **CLOSED & RE-VERIFIED LIVE** (6-pass CSS L3 unescaper + control-char strip, strict geometric `DOMParser("image/svg+xml")` allowlist, tightened `(?:/|$)` lookahead) |
| **`R-06` (`S2.2-1`)** | Plugin JWT Pipeline (`@sec-api` / `@fed-be-federation`) | **HIGH** | Plugin JWTs minted by `PluginTokenService` hit `ValidateAccountStatusAsync` querying `dbContext.Users`, regressing `/plugin-api/*` to HTTP `401` (surfaced by `@owasp-auditor`, verified by `sec-reviewer`). | `SCRIPE-Backend` `88d921d3c` | **CLOSED & VERIFIED** (`DependencyInjection.TokenValidation.cs` validates active tenant for `plugin_token` + shared `SsrfSafeHttpClientHandlerFactory`) |
| **`R-07` (`J3-1` / `J3-2` / `J3-3`)** | Supply Chain / CLI Gates (`@sec-supply`) | **HIGH** | (1) `.gitleaks.toml` `scr_pat` rule used Go RE2-unsupported negative lookahead `(?!...)` crashing scanner; (2) unjustified global `dp_live_` live-key allowlist suppressed real key leaks; (3) `scripe audit --json` failed open on malformed `pnpm`/`dotnet` JSON. | `SCRIPE` `d1c5fdb`, `SCRIPE-Dev-Tools` `01fa10b` | **CLOSED & VERIFIED** (`6/6` `.github/tests/*.mjs`, fail-closed `parseError: true` in `scripe audit --json`) |
| **`R-08` (`J1`)** | Docker Build Context (`@sec-supply` / `@devops-release`) | **HIGH** | `.dockerignore:15` stripped local secret-free `appsettings.Production.json` from local Docker build contexts, breaking container boot (surfaced by `@devops-release`, verified by `sec-reviewer`). | `SCRIPE-Backend` `cc11ad9e5`, `SCRIPE-Dev-Tools` `268f169` | **CLOSED & VERIFIED** (`!src/Host/API/appsettings.Production.json` preserved in local Docker builds; `BE-042` hint aligned; cloud git clones inject env vars per §5.1 #3) |
| **`R-09` (`S2.3-1`)** | Clean-Checkout Hygiene (`@sec-api`) | **HIGH** | Uncommitted developer WIP hunk (`IsPermissionFeatureEnabledAsync`) leaked into `UploadsController.cs:397` in commit `51a6732fe`, breaking clean-checkout compilation (independently caught by `be-arch-reviewer`, `owasp-auditor`, `sec-reviewer`). | `SCRIPE-Backend` `e74943254` | **CLOSED & VERIFIED** (clean hunk revert; `UploadsController` compiles cleanly) |
| **`R-10` (`S3 Docs`)** | Assurance Reporting (`@sec-architect` / `@owasp-auditor`) | **LOW** | Caught arithmetic summary drift (`13+31+4=48`, `3+15+8=26`) in `JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`, plus `F18`/`F41` bucket swap, `F38` description mismatch, and `FieldProjectionMiddleware.FileGuard.cs:11-19` line reference in `OWASP_SECURITY_REQUIREMENTS_TRACEABILITY.md`. | `SCRIPE-Backend` `e1a196eb7`, `bb123b36b` | **CLOSED & VERIFIED** (100% factual alignment confirmed against source) |

---

## 3. Verified Multi-Repository Commit Ledger (Track A + Track B)

All `26/26` net-new platform threats (`3` Critical · `15` High · `8` Medium) and Track A identity federation controls were audited across all `5` primary repositories on `feat/central-identity-federation` (plus `SCRIPE-Coach-App` baseline):

### 3.1 `SCRIPE-Backend` (`feat/central-identity-federation`, reviewed through `49b8f5c76`)
- **API Policy, Session & Host/Infra (`P1`, `S1`, `I1`, `F1a`, `F1b`):** `330795b63`, `1b8461544`, `950fca865`, `0085f65df`, `118982aab`, `feac50f72`, `1c01a2843`, `88d921d3c` — `public-discovery` RL, `scr_guest_session` CSRF + trailing-slash normalization, GET+POST `no-store` incl. `/plugin-api/*` + authenticated `public` override guard, Kestrel banner/limits, `365d` HSTS, `COOP`, endpoint-scoped SAML CSP, post-AuthZ `/hangfire`, `PlatformAdminPolicy` `/metrics`, fail-closed `FallbackPolicy` (`198`-controller assembly gate), shared `SsrfSafeHttpClientHandlerFactory` on IdP probe & webhooks, active-tenant plugin JWT validation.
- **API / SSRF / Webhooks / Uploads (`S2.1`, `S2.2`, `S2.3`):** `8567de9c3`, `31fbcc376`, `51a6732fe`, `e74943254` — Paymob/PayPal Flow A tenant-override removal + `FixedTimeEquals` + `EventId` dedup, connect-time socket-pinning SSRF guard + `AllowAutoRedirect=false`, `WebhookUrlPolicy` (incl. trailing-dot/`*.localhost`), `PluginTokenService` `jti`/`iat`/`scripe_iat_ms` + `PluginTokenValidationGuard`, global `PaginationBounds`/`PaginationNormalizationFilter`, `MediaUploadSecurityPolicy` (SVG inline style + video magic bytes), `AnalyticsExportService` formula/CR-LF neutralization, `ex.Message` scrubs, HMAC `OnboardingSessionGuard`.
- **Multi-Tenant, Domains, FLS, SignalR & Caching (`T1`, `T2`, `T3`, `T4`):** `b446a5575`, `9fffee765`, `a3dc6f086`, `d36731937`, `51480e2a7` — `IDsrSubjectOwnershipVerifier` cross-tenant & protected-admin DSR isolation, mandatory `Ordinal` TXT DNS (`_scripe-verify`) + RFC 1123 FQDN + same-tenant active redirect, dual-root `DownloadService`, `IntegrationsDbContext` exact `WebhookDeliveryLog` filter, `EndpointResourceResolver.ResolveAll` multi-resource FLS union, `EntitlementsTenantAccessGuard`, fail-closed `EfCoreEntityDataExchangeProviderBase.ApplyStrictTenantScope`, `TenantMembershipContextResolver` `IsTenantSuperAdmin` strip + home FLS preservation, cross-module `Site`/`Venue` operational scope verifier + caller ceiling + anti-self-grant, `NotificationHub` `CloseOnAuthenticationExpiration=true`, `AuditHub` `TryDecrypt`, `CachingBehavior` `;opv=` + tenant-scoped eviction, `ExchangePluginTokenCommandHandler` installation+tenant health.
- **Supply Chain, Audit Redaction, OTel & Docker (`J1`):** `8932ab86f`, `cc11ad9e5` — `[AuditRedacted]` across `7` entities/`32` fields, `SpanUrlQueryRedactionProcessor`, `ExternalAuthService` Facebook `Bearer`, `LogPiiMasker`, rootless `Dockerfile` (`USER $APP_UID`), `.dockerignore` preserving local `appsettings.Production.json` for Docker contexts, `<NuGetAudit>true</NuGetAudit>` + floor pins (`0` NuGet CVEs across `88` projects), `backend-ci.yml`.
- **Post-S2 Feature Sync Regression Check:** Audited `64215a462` (`feat(authz-features)`) confirming zero regression on `MiddlewarePipeline`, `DynamicPermissionPolicyProvider`, `FeatureCheckBehavior`, `TenantMembershipContextResolver`, and `AuditHub.ParseTenantIdCore`.
- **Assurance Deliverables Verified:** `6cf0e4ad2` (`JSENTINEL_PARSED_INDEX.md`), `83fc153f2` (`SECURITY_THREAT_MODEL.md`), `b7f00a236` (`SECURITY_HEADERS_AND_BROWSER_POLICY.md`), `e1a196eb7` + `ec9399e78` (`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`, `SECURITY_REMEDIATION_REPORT.md`, `SECURITY_GO_NO_GO.md`), `bed734e05` + `d2af8f80f` + `bb123b36b` + `49b8f5c76` + `fc4272e8c` + `5ed3c33c3` (`OWASP_SECURITY_REQUIREMENTS_TRACEABILITY.md`, `PLATFORM_SECURITY_AUDIT.md`), `efc0c6219` + `d3bd74b37` (`SECURITY_REGRESSION_TEST_MATRIX.md`), `2687585a5` (Track A/B cross-link).

### 3.2 `SCRIPE-Frontend` (`feat/central-identity-federation`, reviewed through `d8ec386ad`)
- **Browser Headers, Nonce CSP, XSS/CSS/SVG/CSV & `postMessage` (`B1`–`B4`):** `ed2a07b3e`, `ed4c1e414`, `7b4547616`, `c036eb63e`, `84be82539` — single per-request 128-bit `x-nonce` CSP in `src/proxy.ts` (no `'unsafe-inline'`, no `'unsafe-eval'`, no `'strict-dynamic'`), `nonce` wired to `NextThemesProvider`, preview-only `SAMEORIGIN`/`frame-ancestors 'self'` with tightened `(?:/|$)` in `next.config.ts:14`, `COOP`/`CORP`/HSTS/`no-store`, `offline.js`/`theme-noflash.js`, self-hosted `OpenDyslexic`, 6-pass CSS L3 sanitizer + strict SVG allowlist, `DOMPurify >= 3.4.17` hooks, sandboxed iframes, CWE-1236 `sanitize-csv.ts`, origin+source+schema `postmessage-security.ts` & `PluginBridge.canRelaySecrets()`.
- **Storage, Service Worker & Session Teardown (`E1`):** `c7f4a2d3e`, `f8b9a9980`, `4595de933` — `scripe-v3-static-only` removing `"/"`, `scr_pending_settings` 7-day principal+tenant envelope, `useDataExchangeJobsStore` `:anon` block + `purge` ordering, `session-cleanup-registry.ts` wiring `scripe:auth-logout` + cross-tab `LOGOUT`, tenant-scoped module storage.
- **Supply Chain, Telemetry Hygiene & CI (`J2`):** `2887eb0cb`, `baaa235aa` — `TelemetryGate` opt-in, `error-handler.ts` 50-entry redaction/purge, `.oxlintrc.json`, `frontend-ci.yml` (`--frozen-lockfile`, high-severity `pnpm audit`, `persist-credentials: false`, `0` pnpm CVEs).
- **Post-S2 Feature Sync & Phase S3 Live QA:** Audited `871195572` (clean) and `d8ec386ad` (`e2e/platform-security-assurance-matrix.spec.ts`, `299L`, `4/4` live Chromium + `4/4` `central-federation-and-account-security.spec.ts`).

### 3.3 `SCRIPE-Dev-Tools`, `SCRIPE-Docs-Portal`, `SCRIPE` Root & Mobile Baseline
- **`SCRIPE-Dev-Tools` (`268f169`):** `e5fbb64`, `01fa10b`, `268f169` — `BE-040..042`, `FE-035..036`, `SECRET_REGISTRY`, redacted `secrets generate`, fail-closed `scripe audit --json`, `BE-042` hint alignment.
- **`SCRIPE-Docs-Portal` (`400935b`):** Track A `19aa792` + `ee8d245` (7-locale Docs + Archify v3.3.0) + `400935b` (`permissions: contents: read`, `persist-credentials: false`).
- **`SCRIPE` Root (`d1c5fdb`):** `dd38cf6`, `d1c5fdb` — Go RE2-valid `.gitleaks.toml` (`scr_pat`, no global `dp_live_` allowlist), root `pnpm-workspace.yaml` floor pins, `.github/tests/*.mjs` CI policy suite.
- **`SCRIPE-Coach-App` (`a51a129`):** Shared-device DB isolation & fail-closed outbox quarantine baseline (recorded for completeness; outside Track B web/API remediation commits).

---

## 4. Independent Audit of Phase S3 QA, OWASP Deliverables & Permanent Gates

### 4.1 `@sec-qa` Live Security E2E (`SCRIPE-Frontend` `d8ec386ad` & `SCRIPE-Backend` `efc0c6219`) — **APPROVED**
Direct source inspection of `SCRIPE-Frontend/e2e/platform-security-assurance-matrix.spec.ts` (`299` lines, compliant with `<= 300L` governance) verified:
- **Zero Test-Integrity Cheats:** `0` `page.route(...)` API mocks, `0` `.skip()` / `.fixme()` suppressions, `0` hardcoded passwords/tokens (retrieves dev password solely via `getDevAdminPassword()`), and `0` weakened production security controls.
- **CSP Violation Monitor Precision (`e2e/platform-security-assurance-matrix.spec.ts:23`):** `attachCspViolationMonitor` explicitly filters `e.blockedURI !== "eval"` while enforcing `0` non-`eval` `securitypolicyviolation` events. `sec-reviewer` verified this is **legitimate and does not weaken CSP**: Zod v4 runs an internal caught `try { Function("") } catch` JIT capability probe at startup which Chromium's enforced CSP rightly blocks (`'unsafe-eval'` remains strictly absent from `script-src` in `SCRIPE-Frontend/src/proxy.ts`). Zero inline-script, resource, frame, or connect violations occurred across all `8/8` live unmocked Chromium journeys (`4/4` platform assurance matrix + `4/4` central federation/passkey/2FA/sudo against live `.NET 10 :5035` with `RateLimiting__Enabled=true` + `Next.js 16.4.6 :3000`).
- **Two Minor Prose Precision Notes in `SECURITY_REGRESSION_TEST_MATRIX.md` (`efc0c6219`) — RESOLVED in `d3bd74b37`:**
  1. Line 40 `_scripe-verification.<host>` updated to canonical `_scripe-verify.<host>` (`appsettings.Production.json:336`, `appsettings.example.json:373`).
  2. Lines 48, 50–52, 54–55, and 70 updated to exact committed Slice T4 xUnit class names (`OperationalScopeAndMembershipHardeningTests`, `CachingBehaviorScopeAndInvalidationTests`, `ExchangePluginTokenHealthSecurityTests`, `SignalRAndNotificationIsolationTests`).

### 4.2 `@owasp-auditor` Deliverables (`bb123b36b`, `49b8f5c76`, `fc4272e8c`, `5ed3c33c3`) — **APPROVED**
Direct diff verification confirmed clean reconciliation of Layer 1 (`318/318` xUnit), Layer 2 (`13/13` files, `65/65` Vitest), Layer 3 (`8/8` live Chromium journeys with transparent citation of `:23` `blockedURI !== "eval"`), Layer 4 (`100/100` arch-check + `6/6` `.github/tests`), and `.gitignore:38` / Railway env-var binding accuracy into `OWASP_SECURITY_REQUIREMENTS_TRACEABILITY.md` and `PLATFORM_SECURITY_AUDIT.md`, with `0` overstated compliance claims and `0` secret hits.

### 4.3 Direct Independent Re-Execution of Permanent Layer 4 Gates (`sec-reviewer`, `2026-11-24`)
`sec-reviewer` directly re-executed the permanent static/CI security gates against repository HEADs (`d1c5fdb` / `49b8f5c76` / `d8ec386ad` / `268f169` / `400935b`):
- `node SCRIPE-Dev-Tools/scripe-cli/dist/bin/scripe.js arch-check --rules BE-040,BE-041,BE-042,FE-035,FE-036 --json` -> **`overallScore: 100`, `frontendScore: 100`, `backendScore: 100`, `totalViolations: 0`** (`0` critical, `0` warning, `0` info).
- `node --test .github/tests/*.mjs` -> **`6/6` passed, `0` failed** (`duration_ms: 713ms`).

---

## 5. External Production Cutover Gates & Carried Residual Risks

To prevent any false sense of live production closure, the following boundaries remain **explicitly open** and are required conditions of our co-signature:

### 5.1 Mandatory External Cloud Preconditions (Block Unconditional Production GO)
1. **Frontend Vercel Cutover:** Deploy `SCRIPE-Frontend` (`feat/central-identity-federation >= d8ec386ad`) to Vercel (`admin.scripe.org`, `*.admin.scripe.org`, `scripe.admin.scripe.org`) so `F02`/`F10`/`F11`/`F28`–`F30` nonce CSP and browser headers take live effect.
2. **Central Auth Host DNS Attachment:** Provision `auth.scripe.org` DNS `CNAME` and Vercel custom domain attachment (resolved `ENOTFOUND` during live edge probe).
3. **Backend Railway Cutover & Mandatory Production Environment Variables:** Deploy `SCRIPE-Backend` (`feat/central-identity-federation >= ec9399e78`) to Railway (`api.scripe.org`). Because `SCRIPE-Backend/.gitignore:38` (`**/appsettings.*.json`) gitignores `src/Host/API/appsettings.Production.json` on fresh cloud git clones, Railway MUST explicitly inject:
   - `ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>` and `ForwardedHeaders__ForwardLimit=2` (eliminating live OpenIddict `ID2083` `400` on `/.well-known/openid-configuration`)
   - `GeoIp__OriginVerificationSecret` (enforcing `403` on direct Railway origin bypasses)
   - `IdEncryption__AllowLegacyPlaintextStringFallback=false` (overrides `IdEncryptionService.cs:43` `true` class default)
   - `Tenancy__VerificationPrefix=_scripe-verify` (overrides `TenancySettings.cs:37` `_scr-verify` class default)
   - `WebAuthn__RpId=admin.scripe.org`, `WebAuthn__UserVerification=required`, and `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false`
   - Keep Backend at **1 replica** until shared `IDataProtectionProvider` key persistence (`PersistKeysTo*`) is configured.
4. **External IdP Secrets & Post-Deploy Smoke Rescan:** Provision external OIDC/OAuth2/SAML client credentials strictly outside git (`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`) and execute the post-deploy verification checklist in `DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md` (`feac50f72`) §3 against live production domains.

### 5.2 Carried Non-Blocking Architectural Backlog (Post-Release)
1. **Category 5 `ASVS 5.0.0 V10.2.2` SSO Login CSRF:** Complete browser-bound state-nonce correlation (top-level `/start` + origin BFF nonce) prior to global production external-SSO activation (`account-link` CSRF is already closed).
2. **`IdEncryption` Legacy Fallback:** Keep `IdEncryption__AllowLegacyPlaintextStringFallback=false` enforced in production (`appsettings.Production.json:397`) and remove legacy plaintext fallback once all legacy API consumers migrate.
3. **Strict L2/L3 Auth Policy Options:** Optional `7`-digit numeric OTP / `PasswordResetExpirationMinutes <= 10` hardening for strict ASVS L2/L3 assessments, alongside documented B2B `ASVS V6.2.5` password policy exception.
4. **Binary Export FLS Migration:** Migrate the `6` frozen binary export endpoint prefixes guarded in `FieldProjectionMiddleware.FileGuard.cs:11-19` to internal cell-level FLS projection.

---

## 6. Independent Reviewer Attestation

- **Independent Reviewer:** `sec-reviewer`
- **Status:** **APPROVED FOR SCOPED GO (Code, Pre-Production Staging & Local UAT) / CONDITIONAL NO-GO (Unconditional Production Cutover Pending §5.1 External Cloud Gates)**
- **Co-Signature Readiness:** Ready to co-sign [`SECURITY_GO_NO_GO.md`](./SECURITY_GO_NO_GO.md) alongside `@sec-architect` and `@pm-gate` upon publication.
