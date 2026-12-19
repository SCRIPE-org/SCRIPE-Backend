# SCRIPE Central Identity Federation — Deployment, Migration & Rollback Runbook

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document Status:** Finalized Operator & Release Engineering Index (Post-Hardening & Live Multi-DB Verified)  
**Branch:** `feat/central-identity-federation`  
**Companion Operator Runbooks (Single Source of Truth Index):**  
- **Edge, DNS, Cloudflare, Railway/Vercel & Production Env Blueprint:** [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) *(commits `85fad8ec1`, `339f54f81`, `b2ab95ac1`, `feac50f72` — DNS/TLS/HSTS/WAF/Transform Rules, `ForwardedHeaders`, env/secret matrices, 7-step `curl`/`dig` smoke checks)*  
- **Real Cloud & Enterprise IdP Setup Runbook:** [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) *(commit `d8049149a` — live public discovery/JWKS/DNS/TLS audit + step-by-step setup for Google, Microsoft Entra ID, GitHub, Enterprise OIDC, Enterprise SAML 2.0, and `User`-only `ExternalAuth:*`; probe caveats A & B resolved in backend commit `56945412d`)*  
- **Track A Architecture & Release Certification Docs:** [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md) · [`SECURITY_REGRESSION_REPORT.md`](./SECURITY_REGRESSION_REPORT.md) · [`AUTHENTICATION_E2E_MATRIX.md`](./AUTHENTICATION_E2E_MATRIX.md) · [`IDENTITY_FINAL_GO_NO_GO.md`](./IDENTITY_FINAL_GO_NO_GO.md)  
- **Track B Enterprise Security Assurance Package (Unified Release Companion):** [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md) *(HTTP framing, Kestrel/Next.js header layering, `/hangfire` & `/metrics` gating, live edge drift)* · [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md) *(4-layer security regression & 4-tier domain × 9-tier identity verification)* · [`SECURITY_GO_NO_GO.md`](../enterprise-assurance/SECURITY_GO_NO_GO.md) *(platform-wide security release verdict)*

---

## 1. Production Origin, DNS, Proxy & Certificate Topology

> See [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §1`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) (`b2ab95ac1`) for exact Cloudflare DNS records, Orange vs. Grey Cloud proxy rules, WAF SAML exceptions, `X-Scripe-Origin-Verify` Transform Rule, and TLS/HSTS settings.

| Origin | Host & Edge Topology | Role & Edge Requirements |
|---|---|---|
| `https://auth.scripe.org` | Cloudflare **Grey Cloud** -> Vercel (`SCRIPE-Frontend`) | Canonical Central Auth UI, `/sso/continue` workspace & hybrid-2FA continuation, SCRIPE-as-IdP `/login` & `/authorize` consent UI. *(Currently **`ENOTFOUND`** — attach domain on Vercel + create Cloudflare `CNAME` prior to rollout.)* |
| `https://api.scripe.org` | Cloudflare **Orange Cloud (Proxied — REQUIRED)** -> Railway (`x-railway-edge`, `SCRIPE-Backend`) | Authoritative `Identity` REST API, OpenIddict `/connect/*` + `/.well-known/*`, SAML IdP `/api/v1/auth/saml/*`, and canonical external callbacks (`GET /api/v1/auth/oidc/callback`, `POST /api/v1/auth/saml/acs/{providerId}`). Must enforce `X-Scripe-Origin-Verify` Transform Rule, health probe on `/health/ready`, and `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2` *(resolves live `HTTP 400 ID2083` & `http://` SAML metadata)*. |
| `https://admin.scripe.org` & `https://{code}.admin.scripe.org` | Cloudflare **Grey Cloud** -> Vercel (`SCRIPE-Frontend`) | Platform & tenant workspace apps; same-site with `api.scripe.org`; retains native password & `"admin.scripe.org"` Passkey login (`Decision 2`). Trigger a fresh Vercel production deployment so `next.config.ts` security headers are live (`#344`). |
| `https://{customDomain}` | Customer DNS `CNAME -> admin.scripe.org` + `TXT _scripe-verify.{domain}` -> Vercel (`SCRIPE-Frontend`) | Verified active, non-suspended custom tenant domain (`GAP-02`). Uses Next.js `/api/auth/session/{establish,refresh,logout}` HMAC micro-relay (`__Host-scripe_refresh_token`, `SameSite=Lax`, **zero third-party cookies across all 14 allowlisted establish modes** including SSO handoff, native login, 2FA, Magic Link, Phone OTP, Passkey, workspace selection, `GET` QR polling, password rotation, impersonation & session revocation) + first-party `POST /api/auth/sso/{bind,consume-binding}` (`__Host-scripe_sso_nonce`) + direct CORS Bearer requests to `api.scripe.org`. |

> **Architecture Decision 1 Guarantee:** External IdP protocol callbacks remain on `https://api.scripe.org`; OpenIddict issuer (`https://api.scripe.org/`), discovery (`/.well-known/openid-configuration`), JWKS (`/.well-known/jwks`), and SAML IdP metadata remain untouched. No new microservice or separate Identity DB is provisioned.

---

## 2. Database Migration Execution (Multi-DB Live Verified — `9aedf12b9`)

Apply the unified additive migration **`AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage`** (`cb373edb5`, schema-aligned in `9aedf12b9`) **before** activating any `CentralFederation` feature flags. All changes are additive and zero-downtime safe:
- Adds `AdminPasskeys.RpId` (`nvarchar(253)` / `character varying(253)` / `VARCHAR2(253)`, SQL-backfilled to `'admin.scripe.org'` for all existing rows; SQL Server backfill wrapped in deferred `EXEC(N'...')` in `9aedf12b9` to prevent `Msg 207` on `--idempotent` scripts).
- Adds `AdminPasskeys.RegistrationOrigin` (`255`) and `WebAuthnChallenges.RpId` (`253`).
- Widens `Admins.TwoFactorSecret` and `Users.TwoFactorSecret` (`100` -> `512`) for `$tfa1$` AES-GCM ciphertext storage (`MFA-02`).
- Replaces unfiltered `IX_AdminPasskeys_CredentialId` with an active-only unique index (`PK-01`):
  - **PostgreSQL 18 (`PostgreSql/20261123164517_...`):** `WHERE (is_deleted = false)` — **live `--idempotent` fresh + replay verified `0` errors (`57` tables, `15/15` migrations)** (`9aedf12b9`, `SCRIPE_UAT`).
  - **SQL Server 2025 Express (`SqlServer/20261123164542_...`):** `WHERE ([IsDeleted]=(0))` — **live `--idempotent` fresh + replay verified `0` errors (`57` tables, `15/15` migrations)** (`9aedf12b9`).
  - **Oracle 21c XE (`Oracle/20261123164600_...` + `9aedf12b9` `IDENTITY` casing alignment):** `CASE WHEN "IS_DELETED" = 0 THEN "CREDENTIAL_ID" END` (`IX_ADMIN_PASSKEYS_ACTIVE_CREDENTIAL_ID` `UNIQUE`) — **live `--idempotent` fresh + replay verified `0 ORA-*` errors (`58` tables in `IDENTITY`, `0` lowercase, `15/15` migrations)** (`9aedf12b9`). *Operational note: execute Oracle `--idempotent` scripts as the `IDENTITY` schema owner (or run `scripe db update -m Identity`) so EF's `USER_TABLES` preamble matches schema ownership.*
- `dotnet ef migrations has-pending-model-changes` verified **`No changes`** across all 3 providers (`#317`).

Execute via SCRIPE CLI:
```bash
scripe db status -m Identity
scripe db update -m Identity
```

---

## 3. Required Configuration, Startup Fail-Closed Guards & Secrets

> **Startup Fail-Closed Guards (`CentralFederationSecretValidator.cs` & `DataProtectionConfiguration.cs`, `564000da8`, `8968bee3b`, `efcacddc8`):** Outside `Development` and `Testing`, `SCRIPE-Backend` **refuses to start** if:
> - `RateLimiting:Enabled` is `false`
> - `AllowedHosts` is `"*"`
> - `Saml:SpBaseUrl` or `Saml:IdpEntityId` is missing or placeholder
> - `EnableCustomDomainFirstPartySessionRelay = true` and `SessionRelayHmacSecret` is missing, `< 32` chars, placed in `appsettings.Production.json`, or matches dev/placeholder patterns (`change-this*`, `SCRIPE_DEV_*`, `*_not_for_production`, or `InternalApiKeyProvider` dev keys)
> - Neither `Cache:Mode == "Redis"` nor `DataProtection:KeyDirectory` is configured, or Data Protection key material (`DataProtection:EncryptionKey` or fallback `IdEncryption:Key`) is `< 32` chars or matches dev/placeholder patterns (`8968bee3b`)
> - `Verification:CodeLength` is outside `6..10` (`ValidateDataAnnotations().ValidateOnStart()`, `efcacddc8`).

> Complete verbatim Render/Railway/Vercel env templates and Cloudflare Transform/WAF rules are maintained in [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §1–§2`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md). Key critical variables:

### 3.1 SCRIPE-Backend (`Host/API` Secret Manager / Env Vars)

| Variable / Key | Required Production Value | Notes |
|---|---|---|
| `AllowedHosts` | `api.scripe.org;<RAILWAY_SERVICE_DOMAIN>.up.railway.app` | Wildcard `"*"` fails startup (`564000da8`) |
| `ForwardedHeaders__Enabled` / `ForwardLimit` / `KnownNetworks__0` | `true` / `2` / `<RAILWAY_EDGE_INTERNAL_CIDR>` | Required to honor `X-Forwarded-Proto: https` & resolve live `ID2083` (`b2ab95ac1`) |
| `GeoIp__RequireCloudflareOriginVerification` / `OriginVerificationSecret` | `true` / `<CSPRNG >= 32 chars>` | Must match Cloudflare `X-Scripe-Origin-Verify` Transform Rule |
| `Tenancy__FrontendBaseUrl` / `Tenancy__AuthBaseUrl` | `https://admin.scripe.org` / `https://auth.scripe.org` | Workspace root & canonical Central Auth UI host |
| `OpenIddict__FrontendBaseUrl` | `https://auth.scripe.org` | Decoupled SCRIPE-as-IdP interactive `/login` & `/authorize` target |
| `Saml__SpBaseUrl` / `Saml__IdpEntityId` | `https://api.scripe.org` / `https://api.scripe.org/api/v1/auth/saml/metadata` | `Saml__SpBaseUrl` drives **both** SAML SP ACS/EntityId and canonical OIDC callback (`OidcClientController.cs:124-127`) |
| `Security__SigningCertificatePfxBase64` | `<base64-pfx-secret>` | OpenIddict & SAML 2.0 X.509 signing cert (external secret store only) |
| `Authentication__CentralFederation__SessionRelayHmacSecret` | `<64-char hex CSPRNG via scripe secrets generate>` | **MUST identically match** FE `SCRIPE_SESSION_RELAY_HMAC_SECRET` (`23abe79`) |
| `RateLimiting__Enabled` / `PasskeyAuthLimit` | `true` / `12` | Fail-closed outside Dev/Testing (`564000da8`); `PasskeyAuthLimit=12` prevents false `429`s across 2-step WebAuthn + Sudo ceremonies (`#329`, `339f54f81`) |
| `WebAuthn__RpId` / `UserVerification` | `admin.scripe.org` / `required` | Keep `admin.scripe.org` (`Decision 2`); `AllowedRpIds = ["admin.scripe.org", "scripe.org"]`; `AllowedOrigins` includes `https://auth.scripe.org`; `UserVerification = "required"` aligned across all 7 `appsettings*.json` (`564000da8`) |
| `Cache__Mode` / `Cache__RedisConnectionString` | `Redis` / `<REDIS_CONNECTION_STRING>` | Required in production for atomic replay, handoff `TryAddAsync`, Sudo, rate-limit consistency, and shared encrypted Data Protection key-ring (`8968bee3b`) |
| `DataProtection__RedisKey` / `EncryptionKey` / `PreviousEncryptionKeys__0` | `dataprotection:keys` / *(optional `>= 32` chars)* / *(rotation)* | Shared AES-256-GCM encrypted XML key-ring stored in Redis (`SCRIPE:dataprotection:keys`); `EncryptionKey` falls back to HKDF-SHA256 derived `IdEncryption__Key` when omitted; `PreviousEncryptionKeys` enables zero-downtime key rotation (`8968bee3b`, `ba2e85344`) |
| `IdEncryption__AllowLegacyPlaintextStringFallback` | `false` | Fail-closed class default (`IdEncryptionOptions.cs`, `ba2e85344`); prevents malformed ciphertext fallback |
| `Verification__CodeLength` / `PasswordResetExpirationMinutes` | `6` (`6..10`) / `10` | Startup & runtime validated OTP policy (`ba2e85344`, `efcacddc8`) |

> **Multi-Replica Persistent Data Protection Key-Ring (`8968bee3b` — Single-Replica Limitation Resolved):** `TfaService` (`$tfa1$` AES-GCM) and `$h1$` backup codes persist via `IdEncryption__Key` and `Verification__VerifierKey`. `OidcConsent.Ticket` and `OidcSession` now persist their ASP.NET Core `IDataProtectionProvider` key-ring in shared Redis (`RedisDataProtectionXmlRepository` with `DtdProcessing.Prohibit` + AES-256-GCM `AuthenticatedXmlEncryptor`/`Decryptor` and `PreviousEncryptionKeys` rotation), supporting multi-replica horizontal scaling and zero-downtime rolling restarts cleanly.

### 3.2 SCRIPE-Frontend (Vercel Next.js Server & Public Env Vars)

| Variable | Value / Scope | Notes |
|---|---|---|
| `NEXT_PUBLIC_AUTH_URL` | `https://auth.scripe.org` | Enables `origin-routing.ts` & `useTenantResolution.ts` central platform detection *(trigger fresh Vercel build after setting)* |
| `NEXT_PUBLIC_APP_URL` / `NEXT_PUBLIC_API_URL` | `https://admin.scripe.org` / `https://api.scripe.org/api` | Browser portal origin & API base URL |
| `SCRIPE_API_INTERNAL_URL` | `https://api.scripe.org/api` | **CRITICAL:** Must transit Cloudflare so `X-Scripe-Origin-Verify` is attached; never point directly at raw origin host |
| `SCRIPE_SESSION_RELAY_HMAC_SECRET` | `<identical 64-char CSPRNG secret>` | Server-only Node runtime secret (never `NEXT_PUBLIC_*`; enforced `>= 32` chars + non-placeholder in `e3eac6f66`) |

---

## 4. Safe Feature-Flag Staged Activation Sequence

All flags under `Authentication:CentralFederation` default to **`false`** in `appsettings.json`, `appsettings.Production.json`, and all `*.example.json` templates (`appsettings.Development.json` sets federation flags `true` while locking `EnableCentralNativeAndPasskeyMigration: false`).

After completing **Section 2 (Migrations)**, **Section 3 (Secrets/Env)**, and [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §3`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) (all 7 edge smoke checks passing, confirming `ID2083` resolved and `auth.scripe.org` live), activate production flags incrementally:

1. **Master Toggle & Dynamic Verified Origin Trust:**
   - Set `Authentication__CentralFederation__Enabled=true`
   - Set `Authentication__CentralFederation__EnableDynamicVerifiedDomainCorsAndCsrf=true`
   - *Verify:* `https://api.scripe.org/health/ready` returns `200`, CORS preflight from `https://auth.scripe.org` and an active verified custom domain succeeds, and unverified/suspended domains return `403`.
2. **Unified SHA-256 Handoff & SCRIPE-as-IdP Decoupling:**
   - Set `Authentication__CentralFederation__EnableUnifiedHandoffTicket=true`
   - Set `Authentication__CentralFederation__DecoupleIdpInteractiveFrontendUrl=true`
   - *Verify:* `/connect/authorize` and `/api/v1/auth/saml/sso` redirect unauthenticated principals to `https://auth.scripe.org/login` & `/authorize` while `/.well-known/openid-configuration` remains untouched on `https://api.scripe.org`.
3. **Central OIDC `GET` Callback (with Grace Window for Legacy `POST`):**
   - Configure external IdPs per [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md §3`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) to register `https://api.scripe.org/api/v1/auth/oidc/callback` (OIDC/OAuth2) and `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}` (SAML SP ACS).
   - Set `Authentication__CentralFederation__EnableCentralOidcGetCallback=true`
   - *Note:* Both probe caveats originally flagged in `REAL_PROVIDER_INTEGRATION_RUNBOOK.md §1.3` (GitHub bare-GET `404` on `/login/oauth/access_token` and Entra `{tenant-id}` placeholder in `Test Connection`) are **resolved in backend commit `56945412d`**. Legacy `POST /api/v1/auth/oidc/callback` remains available as a migration fallback while rejecting anonymous `Purpose == Link` (`913c473b7`).
4. **Custom-Domain First-Party Session Micro-Relay & `ASVS V10.2.2` SSO Login CSRF (Full 14-Mode Parity Ready):**
   - Confirm identical `>= 32`-char secret in `Authentication__CentralFederation__SessionRelayHmacSecret` (BE) and `SCRIPE_SESSION_RELAY_HMAC_SECRET` (FE).
   - Set `Authentication__CentralFederation__EnableCustomDomainFirstPartySessionRelay=true`
   - *Verified Capabilities:*
     - Custom-domain + hybrid-2FA SSO post-MFA handoff bridging (`#227/#228`) is complete (`2d8b207d0`, `3ab7553fb`, `913c473b7`, `fcade6bf8`, `5cb6e7316`, `e3eac6f66`) — both non-2FA and hybrid-2FA custom-domain tenants resolve MFA centrally on `https://auth.scripe.org` before redeeming a tenant-bound single-use `ExternalAuthHandoffTicket`.
     - `ASVS V10.2.2` first-party SSO Login CSRF protection is active and live-E2E verified (`ead632a6a`, `9ca1916e9`, `ac5955af2`, `f93fc3533`, `a2e951352`, `be2b8783b`, `2f962e2a4`): `POST /api/auth/sso/{bind,consume-binding}` binds `__Host-scripe_sso_nonce` across multi-hop `/sso/continue` continuations (Safari ITP / Firefox ETP safe without third-party cookies), `GET /api/v1/auth/oidc/start` binds `__Host-scripe_oidc_tx`, `POST /api/v1/auth/sso/handoff` enforces mandatory `Origin` (`403 MISSING_CALLER_ORIGIN`) + nonce match (`403 SSO_LOGIN_CSRF_MISMATCH`), cross-tenant/unbound workspace selection fails closed (`FED-WS-01`), and `ITenantDomainRepository` fails closed.
     - All **14 allowlisted** custom-domain BFF establish modes (`session-establish-modes.ts`, `c081fded9`, `f93fc3533`, `be2b8783b`, `a2e951352`) operate with zero third-party cookies, and `/2fa/verify` scopes `scr.oidc.session` preservation strictly to pending-ticket external SSO (`c081fded9`).
5. **Decision 2 Mandatory Lock:**
   - **KEEP `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false`** across all environments until the planned future `"scripe.org"` RP ID migration window is separately approved and scheduled.

---

## 5. External Cloud IdP Provisioning (Decision 4)

Because local/repo environments contain **zero** non-production OAuth2/OIDC or SAML IdP credentials (`IDENTITY_AS_BUILT_AUDIT.md §5`), follow [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) (`d8049149a`) step-by-step to onboard:
1. **Google / Google Workspace (OIDC):** Single redirect URI `https://api.scripe.org/api/v1/auth/oidc/callback`; scopes `openid email profile`.
2. **Microsoft Entra ID v2.0 (OIDC):** Single redirect URI `https://api.scripe.org/api/v1/auth/oidc/callback`; enable optional ID token claims **`email` + `xms_edov`**; `Test Connection` now automatically normalizes `{tenant-id}` (`56945412d`).
3. **GitHub (OAuth2):** Single callback `https://api.scripe.org/api/v1/auth/oidc/callback`; mandatory scope **`user:email read:user`**; `Test Connection` now accepts GitHub's POST-only token `404` (`56945412d`).
4. **Enterprise OIDC & SAML 2.0 (Tenant-Scoped):** 2-step SAML ACS workflow (`https://api.scripe.org/api/v1/auth/saml/acs/{encryptedProviderId}`), SP Entity ID driven by `Saml__SpBaseUrl`, `5` supported `ClaimMappingJson` keys, and strict Global vs Tenant isolation (`56945412d`).
5. **Post-Provisioning Live Gate:** Execute unmocked live browser login, `/sso/continue` workspace selection, hybrid-2FA handoff, account linking, and SAML error testing against each provisioned external IdP before flipping customer traffic.

---

## 6. Post-Deploy Smoke Checks & Instant Rollback

### 6.1 Post-Deploy Verification Checklist
Run the full 7-step command script in [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md §3`](./DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) alongside the edge framing, header layering (`COOP`, 365d HSTS, nonce CSP, SAML POST-binding CSP, `AddServerHeader = false`), `/metrics` (`401`/`403`), and `/hangfire` verification criteria in [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md) and [`SECURITY_REGRESSION_TEST_MATRIX.md`](../enterprise-assurance/SECURITY_REGRESSION_TEST_MATRIX.md), verifying:
1. `auth.scripe.org`, `admin.scripe.org`, and `api.scripe.org` DNS resolution.
2. Direct-to-origin lockout (`403`) vs. `/health/ready` (`200`).
3. `GET https://api.scripe.org/.well-known/openid-configuration` (`200`, `"issuer":"https://api.scripe.org/"`), `/.well-known/jwks` (`200`), and `/api/v1/auth/saml/metadata` (`entityID="https://api.scripe.org/..."` over `https://`).
4. `GET https://auth.scripe.org/sso/continue` & `/login` (`200`, HSTS).
5. CORS allowlist (`auth.scripe.org` admitted, `evil.example.com` rejected, `X-Scripe-Relay-Refresh-*` never exposed).
6. Cross-site `GET /oidc/logout` -> `403 OIDC_LOGOUT_CSRF_BLOCKED`; BFF relay `GET -> 405`, `Sec-Fetch-Site: cross-site -> 403`, missing `Origin -> 403`.
7. Active rate limiting returning `HTTP 429` + `Retry-After` on synthetic burst probes.

### 6.2 Instant Zero-Downtime Rollback
- Because `AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage` (`cb373edb5` / `9aedf12b9`) is strictly additive across PostgreSQL, SQL Server, and Oracle, and `TfaService` preserves plaintext fallback for pre-existing `TwoFactorSecret` rows, **no database rollback is needed** for configuration incidents.
- Toggle any regressed `Authentication__CentralFederation__*` flag back to `false` (or set `Authentication__CentralFederation__Enabled=false`) and restart/reload config:
  - `EnableDynamicVerifiedDomainCorsAndCsrf=false` -> reverts instantaneously to static `Cors:AllowedOrigins`.
  - `EnableUnifiedHandoffTicket=false` / `EnableCentralOidcGetCallback=false` -> reverts to legacy `POST /api/v1/auth/oidc/callback` and `CompleteSamlLoginCommand`.
  - `DecoupleIdpInteractiveFrontendUrl=false` -> reverts interactive IdP redirects to `Tenancy:FrontendBaseUrl`.
  - `EnableCustomDomainFirstPartySessionRelay=false` -> immediately causes `SessionRelayAuthenticator` to reject relay headers (`401 SESSION_RELAY_DISABLED`).
