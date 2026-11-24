# SCRIPE Central Identity Federation & Account Security — Final Go / No-Go Sign-Off

**Document Status:** Finalized Stage 6A Release Readiness Verdict (Auth & Central Federation Track)  
**Branch:** `feat/central-identity-federation`  
**Owner:** `fed-architect` (Compiled from verified code, security, multi-DB, CLI, live E2E, and visual certification evidence)  
**Verified Monorepo Commits:**  
- **SCRIPE-Backend:** `3ee2f4b68`..`feac50f72` *(includes `#227/#228` `2d8b207d0`/`3ab7553fb`/`913c473b7`, Cross-Flow `3e174f900`/`1f510a812`, IdP Isolation `56945412d`, Prod-Like Hardening `564000da8`/`4969485ef`/`ff13d9243`/`c4d76dd9e`, Live Multi-DB `9aedf12b9`, Runbooks `d8049149a`/`85fad8ec1`/`339f54f81`/`b2ab95ac1`/`feac50f72`)*  
- **SCRIPE-Frontend:** `4cc3f586a`..`eea985c95` *(includes `UX-SSO-01` `0af51ff1d`, `#227/#228` `fcade6bf8`/`5cb6e7316`, BFF Relay `e3eac6f66`, Profile/Sudo/UX `676da83b0`, Live Prod-Like E2E `eea985c95`)*  
- **SCRIPE-Dev-Tools:** `23abe79`, `50238ed`, `0cc99a3`  
**Unified Release Package Cross-References (Track A ↔ Track B):**  
- **Track B Enterprise Security Assurance Verdict:** [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md)  
- **Track B Edge, Framing & Deployment Verification:** [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md)  
- **Track B 4-Layer Security Regression & Domain/Identity Matrix:** [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md)  

> **OVERALL PLATFORM RELEASE GATE NOTICE:**  
> This document certifies **Track A (Auth & Central Identity Federation)** only. Together with **Track B (Enterprise Security Assurance & Platform Hardening)** — [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md), [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md), and [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md) — these packages form the unified SCRIPE release certification baseline. **Final overall SCRIPE platform production cutover requires both Track A and Track B verdicts plus Category 4 external DevOps/IdP gates to be green.**

---

## 1. Release Gate Scorecard (Auth & Central Federation Track)

| Quality / Security Gate | Verified Evidence | Threshold | Status |
|---|---|---|---|
| **Backend Build (`scripe build backend`)** | `90/90` projects (`0` errors) | `100% HEALTHY` | **PASS** |
| **Frontend Build & Typecheck** | `208/208` routes (`0` errors), `tsc --noEmit` `0`, `scripe lint frontend` `100% HEALTHY` | `100% HEALTHY` | **PASS** |
| **Architecture & Locale Gates** | `scripe arch-check`: BE `94` (`0` critical; Identity `79`, `0` critical), FE `92` (`0` critical); `validate-locales`: `0` missing / `0` undefined (`112` pairs) | `0` critical violations | **PASS** |
| **Backend Automated Security Suites** | Baseline: `API.UnitTests` `702/702` · `AuthorizationGates` `200/200` · `Identity.Application` `1,379/1,379` (`4` pre-existing skipped) · `Passkey` `94/94`. Post-hardening targeted suites: Policy/RateLimit `75/75` API + `33/33` Identity · Session/Recovery `25/25` · Cross-Flow `13/13` + `36/36` + `3/3` · Federation/IdP/SAML `83/83` + `30/30` & final `70/70` + `26/26` | `0` failures | **PASS** |
| **Frontend & CLI Automated Suites** | Baseline `63/63` (`385/385`) + Post-hardening Auth/Relay `33/33` (`186/186`) + Profile/Sudo `21/21` (`136/136`) · CLI `dev-port-options.test.ts` `9/9` (`50238ed`, `0cc99a3`) | `0` failures | **PASS** |
| **Live Multi-DB `--idempotent` Verification (`9aedf12b9`)** | **`0` errors** fresh + replay on **Oracle 21c XE (`XEPDB1`)** (`58` tables in `IDENTITY`, `15` migrations), **SQL Server 2025 Express** (`57` tables, `15` migrations), and **PostgreSQL 18** (`57` tables, `15` migrations); `has-pending-model-changes`: `No changes` | `0` DDL/replay errors on all 3 DBs | **PASS** *(Earlier Oracle HOLD cleared)* |
| **Live Unmocked Prod-Like Chromium E2E (`eea985c95`)** | `9/9` passed (`4/4` in `1.5m` + `5/5` in `1.5m`) against live `:5035` (`RateLimiting__Enabled=true`, `WebAuthn:UserVerification=required`) + `:3000` (paired HMAC secret) + PG `SCRIPE_UAT`, proving genuine **`HTTP 429`**, CSRF/Origin `403`, BFF relay guards, CDP Passkeys, and clean DB restore (`0\|false\|true`) | `0` failures, `0` 5xx, real `429`, clean DB | **PASS** |
| **Final Visual & Bilingual RTL Gallery (`#339`, `#343`)** | `24/24` live unmocked screenshots (`screenshots/final/01..12` + `track2-01..12`, `final_auth_screenshots.md`) visually inspected & signed off **GO** by `@ui-ux-expert` (`UX-SSO-01`, `UX-AUTH-02`, `UX-PROF-01..04` closed) | `0` visual/RTL/overflow defects | **PASS** |
| **45-Item Findings Register & Multi-Reviewer Sign-Off** | `45/45` closed (`2` Critical, `22` High, `15` Medium, `6` Low) + independent **APPROVED** verdicts from `@sec-architect`, `@owasp-auditor`, `@be-reviewer`, `@be-arch-reviewer`, `@fe-reviewer`, and `@ui-ux-expert` | All Critical/High closed | **PASS** |
| **Decision 2 Native/Passkey Migration Lock** | `EnableCentralNativeAndPasskeyMigration: false` locked across all `appsettings*.json` & `CentralFederationOptions.cs:35`; `WebAuthn:RpId` (`admin.scripe.org`) unchanged; `WebAuthn:UserVerification = "required"` across all 7 configs | Strictly `false` / RP ID preserved | **VERIFIED LOCKED** |

---

## 2. Strict 5-Category Final Release Matrix

### Category 1 — Implemented and Verified Locally (`PASS — CODE & LIVE LOCAL UAT COMPLETE`)
- **Core Account Security & Native Auth:** Admin & User password login, dynamic tenant password policy, multi-tenant end-user recovery & email/phone verification isolation (`c4d76dd9e`), in-place password rotation preserving `AbsoluteExpiresAtOverride` (`ff13d9243`), TOTP `$tfa1$` AES-GCM + `$h1$` HMAC backup codes, mandatory MFA wall (`mfa_enroll=true`, `0` 403s, `UX-PROF-01`/`03`), and `SwitchTenantContext` impersonation block + `MembershipMode` MFA wall (`ff13d9243`).
- **W3C WebAuthn Passkeys:** Active-only filtered unique index re-registration across PostgreSQL, SQL Server & Oracle (`cb373edb5`, `9aedf12b9`), pre-signature tenant/soft-delete health check, `UserVerification = "required"` across all 7 `appsettings*.json` (`564000da8`), `PasskeyAuthLimit = 12` alignment (`#329`, `339f54f81`), dual-RP schema groundwork (`admin.scripe.org` + `scripe.org`), live CDP WebAuthn enroll/login/biometric-Sudo/delete/re-enroll (`eea985c95`).
- **Global Sudo Step-Up & Cross-Flow Revocation:** `ISovereignSudoProtectedCommand` coverage across account, IdP, OAuth, PIN, `TransferProtection`, `RevokeSession`, `ResetAdminPassword`, `AssignRoleToAdmin`, `SyncAdminRoles`, and security-policy `Update*TenantSettings` (`4c3692a07`, `4969485ef`); fail-closed CIDR checks (`4969485ef`); per-session JTI revocation (`3a1a6a1ba`) + concurrent eviction JTI blacklisting (`ff13d9243`); explicit Sudo eviction on password reset/change, refresh reuse, full `RevokeAllSessions`, and anonymous BFF relay `/logout` (`3e174f900`); delegated `Disable2FA` caller Sudo (`3e174f900`); sole-login external unlink guard (`1f510a812`); global `<SudoVerificationModal />` (`UX-PROF-02`, `FE-PROF-01` across 8 views).
- **Central Federation Core, Custom-Domain + Hybrid-2FA Bridging (`#227/#228`) & IdP Isolation:** Central `GET /api/v1/auth/oidc/callback`, SHA-256 single-use atomic `ExternalAuthHandoffTicket`, post-MFA custom-domain handoff bridging (`2d8b207d0`, `3ab7553fb`, `913c473b7`, `fcade6bf8`, `5cb6e7316`), deferred authenticated link commit (`PendingExternalLink`) + anonymous legacy POST link block (`913c473b7`), Global vs Tenant IdP policy isolation + GitHub/Entra `Test Connection` probe fixes (`56945412d`), SAML Bearer `Recipient` validation (`913c473b7`), SCRIPE-as-IdP OpenIddict/SAML compatibility + `POST ~/oidc/logout` CSRF guard (`564000da8`), hardened `/api/auth/session/{establish,refresh,logout}` HMAC micro-relay (`e3eac6f66`, `564000da8`), startup fail-closed guards (`RateLimiting:Enabled=true`, `AllowedHosts != "*"`, `GlobalLimiter`, `564000da8`), and framed `UX-SSO-01` error UI (`0af51ff1d`, `5cb6e7316`, `24/24` screenshots).
- **Multi-DB Migrations & CLI Tooling:** Live `--idempotent` 0-error verification on Oracle 21c XE (`XEPDB1`), SQL Server 2025 Express, and PostgreSQL 18 (`9aedf12b9`); `scripe` CLI secret sync (`23abe79`) & `-p`/`--port` / `--docs-port` validation (`50238ed`, `0cc99a3`).

### Category 2 — Verified Against Real External Providers (`PUBLIC DISCOVERY ONLY — LIVE CLOUD SIGN-IN NOT YET EXECUTED`)
- **Verified Live Unmocked (`REAL_PROVIDER_INTEGRATION_RUNBOOK.md §1.1`, `d8049149a`):**
  - Google OIDC discovery (`HTTP 200`, `S256`, `2` JWKS keys).
  - Microsoft Entra ID v2.0 `common` (`7` JWKS keys) & `organizations` (`5` JWKS keys) templated-issuer discovery (`HTTP 200`).
  - Apple OIDC discovery (`HTTP 200`, `3` JWKS keys, `User`-only channel).
  - GitHub OAuth2 authorize (`302`), UserInfo (`401`), `/user/emails` (`401`), and POST-only token endpoint contract (`404` on bare GET — handled in `56945412d`).
  - Live SCRIPE DNS/TLS probe confirming `scripe.org` & `admin.scripe.org` live on Vercel, while flagging `auth.scripe.org` `ENOTFOUND` and `api.scripe.org` `HTTP 400 ID2083`.
- **NOT Yet Verified Against Real External Providers:** End-to-end live browser sign-in, workspace selection, hybrid-2FA handoff, and account linking against real Google, Microsoft Entra ID, GitHub, Apple, Facebook, or third-party SAML 2.0 cloud IdPs (no mocked provider is claimed as external verification).

### Category 3 — Deployment-Ready But Not Activated (`FEATURE-FLAGGED OFF BY DEFAULT`)
- **Staged Central Federation Flags (`appsettings.Production.json`, all default `false`):**
  - `Authentication:CentralFederation:Enabled`
  - `Authentication:CentralFederation:EnableDynamicVerifiedDomainCorsAndCsrf`
  - `Authentication:CentralFederation:EnableUnifiedHandoffTicket`
  - `Authentication:CentralFederation:DecoupleIdpInteractiveFrontendUrl`
  - `Authentication:CentralFederation:EnableCentralOidcGetCallback`
  - `Authentication:CentralFederation:EnableCustomDomainFirstPartySessionRelay` *(now ready for both non-2FA and hybrid-2FA custom-domain tenants once env/edge prerequisites in Category 4 clear)*
- **Intentionally Locked `false` by Architecture Decision 2 (`NO-GO BY DESIGN`):**
  - `Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration = false` (dual-RP `AdminPasskey.RpId` schema & `AllowedRpIds = ["admin.scripe.org", "scripe.org"]` are deployed inertly with zero impact on existing passkeys until a separately scheduled migration window).

### Category 4 — Blocked by External Configuration (`DEVOPS & CLOUD IDP ACTION REQUIRED`)
1. **`auth.scripe.org` DNS & Vercel Custom Domain (`ENOTFOUND`):** Attach `auth.scripe.org` to the Vercel `SCRIPE-Frontend` project, create its Cloudflare Grey-Cloud `CNAME`, verify HTTPS/HSTS, and set `NEXT_PUBLIC_AUTH_URL=https://auth.scripe.org` + `SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api` + `SCRIPE_SESSION_RELAY_HMAC_SECRET` (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §1–§2`, `b2ab95ac1`).
2. **`api.scripe.org` Reverse-Proxy `ForwardedHeaders` (`HTTP 400 ID2083`) & Production Env Deploy:** Deploy `feat/central-identity-federation` to Railway (`x-railway-edge`), configure `ForwardedHeaders__Enabled=true`, `ForwardedHeaders__ForwardLimit=2`, `ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>`, `AllowedHosts`, `GeoIp__OriginVerificationSecret` (matching Cloudflare `X-Scripe-Origin-Verify` Transform Rule), `Saml__SpBaseUrl=https://api.scripe.org`, `Saml__IdpEntityId`, `Authentication__CentralFederation__SessionRelayHmacSecret`, `RateLimiting__PasskeyAuthLimit=12`, and verify `/.well-known/openid-configuration` returns `HTTP 200` + `https://` SAML metadata (`b2ab95ac1`).
3. **Fresh Vercel Production Deployment (Header Drift `#344`):** Trigger a fresh Vercel deploy of `SCRIPE-Frontend` so `next.config.ts` security headers ship to `admin.scripe.org` / `*.admin.scripe.org` / `auth.scripe.org`.
4. **Real Cloud IdP App Registrations & SAML Metadata (`Decision 4`):** Provision real sandbox/production Client IDs, Secrets, and SAML IdP certificates in Google Cloud, Microsoft Entra ID (`email` + `xms_edov`), GitHub (`user:email read:user`), and Enterprise SAML IdPs per [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) and execute unmocked live external-IdP browser verification.

### Category 5 — Remaining Defects or Limitations (`TRACKED POST-RELEASE & PARALLEL GATES`)
1. **Track B Enterprise Security Assurance & Hardening Co-Sign (`PLATFORM RELEASE GATE`):** Overall SCRIPE production release GO is unified across Track A and Track B — see [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md), [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md), and [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md) for final platform-wide security sign-off, 4-layer regression evidence, and edge deployment verification.
2. **SSO Login CSRF Browser State-Nonce Correlation (`ASVS 5.0.0 V10.2.2`, `#308 #3` / `#310 #2`):** Account-link CSRF is closed (`PendingExternalLink` + legacy POST caller auth in `913c473b7`). Browser state-nonce correlation for cross-origin `/challenge` -> central callback Login CSRF (via top-level `/start` redirect + first-party origin BFF nonce) is intentionally deferred to a dedicated FE+BE slice prior to global production SSO activation so Safari ITP / Firefox ETP third-party cookie blocking does not break custom-domain sign-in.
3. **ASP.NET Core `IDataProtectionProvider` Multi-Replica Key-Ring Persistence (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §0.1 #4`):** Keep `SCRIPE-Backend` at 1 replica until Redis/DB DataProtection key-ring persistence is configured for `OidcConsent.Ticket` and `OidcSession` (TOTP `$tfa1$` and `$h1$` backup codes already survive restarts cleanly via static keys).
4. **Minor Non-Blocking Defense-in-Depth Refinements (`#296`, `#311 §4`):** (a) Scope `CookieAuthMiddleware.Relay.cs:204` `scr.oidc.session` preservation strictly to pending-ticket SSO `/2fa/verify` calls; (b) require explicit HTTP `Origin` on non-continuation `/api/v1/auth/sso/handoff` calls when `ticket.ReturnOrigin` is present; (c) remove the unreachable `_tenantDomainRepository is null` fallback in `ProcessOidcCallbackCommandHandler.WorkspaceAndLinking.cs:222`.

---

## 3. Scoped Go / No-Go Verdict Summary

| Scope | Verdict | Condition / Gate |
|---|---|---|
| **Auth & Central Federation Codebase (Account Security, Passkeys, Sudo, Custom-Domain + Hybrid-2FA Relay, IdP Isolation, Multi-DB Oracle/SQL/PG)** | **GO (TRACK COMPLETE — READY FOR MERGE & STAGED DEPLOY)** | All `45/45` audit findings + post-audit hardening, hybrid-2FA, cross-flow & multi-DB items verified (`9/9` live prod-like E2E + `24/24` visual gallery + live Oracle/SQL/PG `0` errors). |
| **Live Production Central Federation Activation (`*.scripe.org` + Custom Domains)** | **CONDITIONAL GO (PENDING CATEGORY 4 EXTERNAL DEVOPS & IDPs)** | Clear Category 4 (`auth.scripe.org` DNS/Vercel, `api.scripe.org` Railway `ForwardedHeaders`, fresh Vercel deploy, real IdP credentials) + pass 7-step smoke checks + evaluate Category 5 #2 before global SSO activation. |
| **Centralized Native Password / Passkey Migration (`EnableCentralNativeAndPasskeyMigration`)** | **NO-GO / LOCKED `false` BY DESIGN (`Decision 2`)** | Remains `false` across all environments until separately approved `"scripe.org"` RP ID migration window. |
| **Overall SCRIPE Platform Production Release** | **UNIFIED TRACK A + TRACK B GATE (PENDING EXTERNAL CUTOVER)** | Final platform production cutover requires Track A (`IDENTITY_FINAL_GO_NO_GO.md`), Track B ([`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md), [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md), [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md)), and Category 4 external Railway/Vercel/Cloudflare/IdP gates to pass. |
