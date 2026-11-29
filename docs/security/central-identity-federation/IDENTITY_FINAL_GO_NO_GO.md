# SCRIPE Central Identity Federation & Account Security — Final Go / No-Go Sign-Off

**Document Status:** Finalized Release Readiness Verdict — Track A Complete (`0` Unresolved Actionable Engineering Defects)  
**Branch:** `feat/central-identity-federation`  
**Owner:** `fed-architect` (Compiled from verified code, security, multi-DB, CLI, live E2E, and visual certification evidence)  
**Verified Monorepo Commits:**  
- **SCRIPE-Backend:** `3ee2f4b68`..`ac5955af2` *(includes `#227/#228` `2d8b207d0`/`3ab7553fb`/`913c473b7`, Cross-Flow `3e174f900`/`1f510a812`, IdP Isolation `56945412d`, Prod-Like Hardening `564000da8`/`4969485ef`/`ff13d9243`/`c4d76dd9e`, Live Multi-DB `9aedf12b9`, Redis AES-256-GCM Data Protection `8968bee3b`, Safe Defaults & Role Sudo `ba2e85344`/`efcacddc8`, Binary Export FLS `1d8a856c1`, Scoped OIDC Cookie & QR/Relay Parity `c081fded9`, `ASVS V10.2.2` SSO Login CSRF & Validator Fix `ead632a6a`/`9ca1916e9`/`ac5955af2`, Runbooks `d8049149a`/`85fad8ec1`/`339f54f81`/`b2ab95ac1`/`feac50f72`)*  
- **SCRIPE-Frontend:** `4cc3f586a`..`2f962e2a4` *(includes `UX-SSO-01` `0af51ff1d`, `#227/#228` `fcade6bf8`/`5cb6e7316`, BFF Relay `e3eac6f66`, Profile/Sudo/UX `676da83b0`, Live Prod-Like E2E `eea985c95`, Full 14-Mode BFF & First-Party SSO Nonce Binding `f93fc3533`/`be2b8783b`/`a2e951352`, Live SSO CSRF & Custom-Domain Relay E2E `2f962e2a4`)*  
- **SCRIPE-Dev-Tools:** `23abe79`, `50238ed`, `0cc99a3`  
**Unified Release Package Cross-References (Track A ↔ Track B):**  
- **Track B Enterprise Security Assurance Verdict:** [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md)  
- **Track B Edge, Framing & Deployment Verification:** [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md)  
- **Track B 4-Layer Security Regression & Domain/Identity Matrix:** [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md)  

> **UNIFIED PLATFORM RELEASE GATE NOTICE:**  
> Track A (**Auth & Central Identity Federation**) and Track B (**Enterprise Security Assurance & Platform Hardening** — [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md), [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md), [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md)) together form the unified SCRIPE release certification baseline with **`0` unresolved actionable engineering defects**. **Final live production cutover requires clearing Category 4 external DevOps & cloud IdP gates.**

---

## 1. Release Gate Scorecard (Auth & Central Federation Track)

| Quality / Security Gate | Verified Evidence | Threshold | Status |
|---|---|---|---|
| **Backend Build & Clean Architecture** | `90/90` projects (`0` errors); `scripe arch-check --target backend --json` score **`95`** (`0` critical; `BE-001`, `BE-004`, `BE-020`, `BE-036`, `BE-037`, `BE-040..042` `0` violations) | `100% HEALTHY`, `0` critical | **PASS** |
| **Frontend Build, Lint & Architecture** | `210/210` build steps (`0` errors), `tsc --noEmit` `0`, `scripe lint frontend` `100% HEALTHY`, `FE-020`/`034`/`035`/`036` score **`99`** (`0` critical), `validate-locales` `0` missing/undefined (`112` pairs) | `100% HEALTHY`, `0` critical | **PASS** |
| **Backend Automated Security Suites** | Baseline: `API.UnitTests` `702/702` · `AuthorizationGates` `200/200` · `Identity.Application` `1,379/1,379` (`4` pre-existing skipped) · `Passkey` `94/94`. Final targeted post-closure regression (`#563`, post-`ac5955af2`): **`150/150` passed (`0` failed)** (`74/74` `API.UnitTests` + `76/76` `Identity.Application.Tests`) | `0` failures | **PASS** |
| **Frontend & CLI Automated Suites** | Baseline `63/63` (`385/385`) + Auth/Relay `33/33` (`186/186`) + Profile/Sudo `21/21` (`136/136`) + Final targeted SSO CSRF/Relay/Role Sudo **`5/5` (`31/31`, `#563`)** · CLI `dev-port-options.test.ts` **`9/9`** (`50238ed`, `0cc99a3`) | `0` failures | **PASS** |
| **Live Multi-DB `--idempotent` Verification (`9aedf12b9`)** | **`0` errors** fresh + replay on **Oracle 21c XE (`XEPDB1`)** (`58` tables in `IDENTITY`, `15` migrations), **SQL Server 2025 Express** (`57` tables, `15` migrations), and **PostgreSQL 18** (`57` tables, `15` migrations); `has-pending-model-changes`: `No changes` | `0` DDL/replay errors on all 3 DBs | **PASS** |
| **Live Unmocked Prod-Like Chromium E2E (`2f962e2a4`, `eea985c95`, `#563`)** | **`11/11` passed** (`e2e/sso-csrf-and-custom-domain-relay.spec.ts` `3/3` in `18.2s` + `e2e/platform-security-assurance-matrix.spec.ts` `4/4` in `18.1s` + `e2e/central-federation-and-account-security.spec.ts` `4/4` in `1.6m`; `0` non-`eval` CSP violations) + Track 1 parity `e2e/auth-security-and-recovery.spec.ts` `5/5` (`eea985c95`, genuine `HTTP 429` proof); `SCRIPE_UAT` verified restored (`0\|f\|t`) | `0` failures, `0` 5xx, `0` CSP violations, clean DB | **PASS** |
| **Final Visual & Bilingual RTL Gallery (`#339`, `#343`)** | `24/24` live unmocked screenshots (`screenshots/final/01..12` + `track2-01..12`, `final_auth_screenshots.md`) visually inspected & signed off **GO** by `@ui-ux-expert` (`UX-SSO-01`, `UX-AUTH-02`, `UX-PROF-01..04` closed) | `0` visual/RTL/overflow defects | **PASS** |
| **45-Item Findings + Unanimous Multi-Reviewer Sign-Off** | `45/45` audit items + `100%` of post-audit residual hardening slices closed; unanimously **APPROVED** by `@sec-reviewer`, `@owasp-auditor`, `@be-reviewer`, `@be-arch-reviewer`, `@fe-reviewer`, and `@ui-ux-expert` (`#558`–`#565`) | All Critical/High/Actionable items closed | **PASS** |
| **Decision 2 Native/Passkey Migration Lock** | `EnableCentralNativeAndPasskeyMigration: false` locked across all `appsettings*.json` & `CentralFederationOptions.cs:35`; `WebAuthn:RpId` (`admin.scripe.org`) unchanged; `WebAuthn:UserVerification = "required"` across all 7 configs | Strictly `false` / RP ID preserved | **VERIFIED LOCKED** |

---

## 2. Strict 5-Category Final Release Matrix

### Category 1 — Implemented and Verified Locally (`PASS — 100% ACTIONABLE SCOPE COMPLETE`)
- **Multi-Replica Encrypted Shared `IDataProtectionProvider` Key-Ring (`8968bee3b`, `#257`):** Persists AES-256-GCM encrypted XML keys (HKDF-SHA256 derived from optional `DataProtection:EncryptionKey` falling back to `IdEncryption:Key` + `PreviousEncryptionKeys` rotation, `DtdProcessing.Prohibit`, zero plaintext `<masterKey>`) in shared Redis (`SCRIPE:dataprotection:keys`) with Production fail-closed startup guards, enabling horizontal scaling and zero-downtime rolling restarts for `OidcConsent.Ticket` and `OidcSession`.
- **`ASVS V10.2.2` First-Party SSO Login CSRF & Fail-Closed Handoff (`ead632a6a`, `9ca1916e9`, `ac5955af2`, `f93fc3533`, `be2b8783b`, `a2e951352`, `2f962e2a4`):** First-party `POST /api/auth/sso/{bind,consume-binding}` (`__Host-scripe_sso_nonce`, Safari ITP / Firefox ETP safe across multi-hop `/sso/continue` continuations); `GET /api/v1/auth/oidc/start` sets `__Host-scripe_oidc_tx` (with `FED-TX-01` HTTPS cookie-tossing protection); `POST /api/v1/auth/sso/handoff` enforces mandatory `Origin` (`403 MISSING_CALLER_ORIGIN`) + `browserBindingNonce` match (`403 SSO_LOGIN_CSRF_MISMATCH`); `CompleteOidcWorkspaceSelectionCommandHandler` fails closed on cross-tenant/unbound workspace selection (`FED-WS-01`); `ITenantDomainRepository` fails closed; `ProcessOidcCallbackCommandValidator` (`ac5955af2`) aligned for server-controlled `CentralStateOnly`.
- **Full 14-Mode Custom-Domain BFF Parity & Scoped `scr.oidc.session` (`c081fded9`, `f93fc3533`, `be2b8783b`, `a2e951352`, `2f962e2a4`):** Zero third-party `api.scripe.org` cookies required across all 14 allowlisted establish modes (`sso-handoff`, `admin-login`, `admin-2fa`, `user-2fa`, `magic-link-verify`, `phone-otp-verify`, `passkey-verify`, `workspace-selection`, `qr-status` `GET`, `force-change-password`, `change-password`, `impersonate`, `stop-impersonation`, `revoke-other-sessions`; `400 invalid_establish_mode` for unknown modes), forwarding `Authorization`/`X-Sudo-Token`, injecting `__Host-scripe_refresh_token` on rotations, and scoping `/2fa/verify` `scr.oidc.session` preservation strictly to pending-ticket external SSO flows (`c081fded9`).
- **Safe Security Defaults, OTP Validation, Role Permissions Sudo & Binary Export FLS (`ba2e85344`, `efcacddc8`, `1d8a856c1`, `be2b8783b`):** `IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `VerificationSettings.PasswordResetExpirationMinutes = 10` & `CodeLength` `6..10` (`ValidateOnStart()` + `OtpService` guard), `TenancySettings` `_scripe-verify`/`nxr_` defaults, `AssignPermissionsToRoleCommand` Sudo + FE `isSudoCancelledError` guards, and `F-4` binary export cell/DTO FLS.
- **Core Account Security, Passkeys, Sudo, Cross-Flow, IdP Isolation, Multi-DB & CLI:** Full `45/45` audit closure, custom-domain + hybrid-2FA bridging (`#227/#228`), Global vs Tenant IdP policy isolation + GitHub/Entra `Test Connection` fixes (`56945412d`), SAML Bearer `Recipient` validation (`913c473b7`), `WebAuthn:UserVerification = "required"` across all 7 configs + `PasskeyAuthLimit = 12` (`564000da8`, `#329`), live `--idempotent` 0-error verification on Oracle 21c XE / SQL Server 2025 / PostgreSQL 18 (`9aedf12b9`), live unmocked Chromium E2E (`11/11` + `5/5`, `0` CSP violations), `24/24` visual gallery (`#339`, `#343`), and CLI `--port`/`--docs-port` (`50238ed`, `0cc99a3`).

### Category 2 — Verified Against Real External Providers (`PUBLIC DISCOVERY ONLY — LIVE CLOUD SIGN-IN NOT YET EXECUTED`)
- **Verified Live Unmocked (`REAL_PROVIDER_INTEGRATION_RUNBOOK.md §1.1`, `d8049149a`):**
  - Google OIDC discovery (`HTTP 200`, `S256`, `2` JWKS keys).
  - Microsoft Entra ID v2.0 `common` (`7` JWKS keys) & `organizations` (`5` JWKS keys) templated-issuer discovery (`HTTP 200`).
  - Apple OIDC discovery (`HTTP 200`, `3` JWKS keys, `User`-only channel).
  - GitHub OAuth2 authorize (`302`), UserInfo (`401`), `/user/emails` (`401`), and POST-only token endpoint contract (`404` on bare GET — handled in `56945412d`).
  - Live SCRIPE DNS/TLS probe confirming `scripe.org` & `admin.scripe.org` live on Vercel, while identifying `auth.scripe.org` `ENOTFOUND` and `api.scripe.org` `HTTP 400 ID2083`.
- **NOT Yet Verified Against Real External Providers:** End-to-end live browser sign-in, workspace selection, hybrid-2FA handoff, and account linking against real Google, Microsoft Entra ID, GitHub, Apple, Facebook, or third-party SAML 2.0 cloud IdPs (no mocked provider is claimed as external verification).

### Category 3 — Deployment-Ready But Not Activated (`FEATURE-FLAGGED OFF BY DEFAULT`)
- **Staged Central Federation Flags (`appsettings.Production.json`, all default `false`):**
  - `Authentication:CentralFederation:Enabled`
  - `Authentication:CentralFederation:EnableDynamicVerifiedDomainCorsAndCsrf`
  - `Authentication:CentralFederation:EnableUnifiedHandoffTicket`
  - `Authentication:CentralFederation:DecoupleIdpInteractiveFrontendUrl`
  - `Authentication:CentralFederation:EnableCentralOidcGetCallback`
  - `Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay` *(ready across all 14 establish modes + `ASVS V10.2.2` SSO Login CSRF once Category 4 env/edge prerequisites clear)*
- **Intentionally Locked `false` by Architecture Decision 2 (`NO-GO BY DESIGN`):**
  - `Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration = false` (dual-RP `AdminPasskey.RpId` schema & `AllowedRpIds = ["admin.scripe.org", "scripe.org"]` are deployed inertly with zero impact on existing passkeys until a separately scheduled migration window).

### Category 4 — Blocked by External Configuration (`DEVOPS & CLOUD IDP ACTION REQUIRED`)
1. **`auth.scripe.org` DNS & Vercel Custom Domain (`ENOTFOUND`):** Attach `auth.scripe.org` to the Vercel `SCRIPE-Frontend` project, create its Cloudflare Grey-Cloud `CNAME`, verify HTTPS/HSTS, and set `NEXT_PUBLIC_AUTH_URL=https://auth.scripe.org` + `SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api` + `SCRIPE_SESSION_RELAY_HMAC_SECRET` (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §1–§2`).
2. **`api.scripe.org` Reverse-Proxy `ForwardedHeaders` (`HTTP 400 ID2083`) & Production Env Deploy:** Deploy `feat/central-identity-federation` to Railway (`x-railway-edge`), configure `ForwardedHeaders__Enabled=true`, `ForwardedHeaders__ForwardLimit=2`, `ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>`, `AllowedHosts`, `GeoIp__OriginVerificationSecret` (matching Cloudflare `X-Scripe-Origin-Verify` Transform Rule), `Saml__SpBaseUrl=https://api.scripe.org`, `Saml__IdpEntityId`, `Authentication__CentralFederation__SessionRelayHmacSecret`, `DataProtection__RedisKey=dataprotection:keys` (with optional `DataProtection__EncryptionKey` / `DataProtection__PreviousEncryptionKeys`), `IdEncryption__AllowLegacyPlaintextStringFallback=false`, `Verification__PasswordResetExpirationMinutes=10`, `RateLimiting__PasskeyAuthLimit=12`, and verify `/.well-known/openid-configuration` returns `HTTP 200` + `https://` SAML metadata.
3. **Fresh Vercel Production Deployment (Header Drift `#344`):** Trigger a fresh Vercel deploy of `SCRIPE-Frontend` so nonce CSP, HSTS, COOP, and `X-Frame-Options` headers ship to `admin.scripe.org` / `*.admin.scripe.org` / `auth.scripe.org`.
4. **Real Cloud IdP App Registrations & SAML Metadata (`Decision 4`):** Provision real sandbox/production Client IDs, Secrets, and SAML IdP certificates in Google Cloud, Microsoft Entra ID (`email` + `xms_edov`), GitHub (`user:email read:user`), and Enterprise SAML IdPs per [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) and execute unmocked live external-IdP browser verification.

### Category 5 — Remaining Defects or Limitations (`0 UNRESOLVED ACTIONABLE ENGINEERING ITEMS`)
- **Actionable Implementation Defects Remaining:** **`0`** — All previously tracked engineering items (`#257` multi-replica Data Protection key-ring, `#308/#310` `ASVS V10.2.2` SSO Login CSRF, `#296` scoped `/2fa/verify` `scr.oidc.session`, `#311 §4` mandatory handoff `Origin` + fail-closed `ITenantDomainRepository`, 14-mode custom-domain BFF parity, fail-closed `IdEncryption` / OTP / tenancy defaults, `AssignPermissionsToRoleCommand` Sudo, and `F-4` binary export FLS) are **CLOSED and verified**.
- **Intentional Product / Architecture Policies (Non-Defects):**
  1. **Architecture Decision 2 (`EnableCentralNativeAndPasskeyMigration = false`):** Native password and WebAuthn passkey login remain anchored on existing origins with `WebAuthn:RpId = "admin.scripe.org"` until the future `"scripe.org"` RP ID migration window is separately approved.
  2. **Enterprise B2B Password Complexity Policy (`ASVS V6.2.5`):** Configurable tenant password-composition rules remain available for enterprise B2B compliance alongside breached-password and length controls (see [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md)).

---

## 3. Scoped Go / No-Go Verdict Summary

| Scope | Verdict | Condition / Gate |
|---|---|---|
| **Auth & Central Federation Codebase (Track A — Account Security, Passkeys, Sudo, `V10.2.2` SSO Login CSRF, 14-Mode Custom-Domain + Hybrid-2FA BFF, Multi-Replica Redis Data Protection, IdP Isolation, Live Oracle/SQL/PG)** | **GO (CODE, MERGE, PRE-PROD & LOCAL UAT COMPLETE)** | `45/45` audit findings + `100%` of post-audit hardening items closed (`0` unresolved actionable engineering defects; `150/150` BE xUnit, `31/31` FE Vitest, `11/11` + `5/5` live Chromium E2E, `24/24` visual gallery, live Oracle/SQL/PG `0` errors). |
| **Live Production Central Federation Cutover (`*.scripe.org` + Custom Domains)** | **CONDITIONAL GO (PENDING CATEGORY 4 EXTERNAL DEVOPS & IDPs)** | Clear Category 4 (`auth.scripe.org` DNS/Vercel, `api.scripe.org` Railway `ForwardedHeaders` + env vars, fresh Vercel deploy, real cloud IdP credentials) and pass [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §3`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) smoke checks. |
| **Centralized Native Password / Passkey Migration (`EnableCentralNativeAndPasskeyMigration`)** | **NO-GO / LOCKED `false` BY DESIGN (`Decision 2`)** | Remains `false` across all environments until separately approved `"scripe.org"` RP ID migration window. |
| **Overall SCRIPE Platform Production Release (Track A + Track B)** | **SCOPED GO (CODE / MERGE / PRE-PROD) · CONDITIONAL NO-GO FOR LIVE CUTOVER PENDING CATEGORY 4** | Unified Track A (`IDENTITY_FINAL_GO_NO_GO.md`) + Track B ([`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md), [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md), [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md)) have **`0` unresolved engineering defects**; live production cutover proceeds once Category 4 external Railway/Vercel/Cloudflare/IdP gates pass. |
