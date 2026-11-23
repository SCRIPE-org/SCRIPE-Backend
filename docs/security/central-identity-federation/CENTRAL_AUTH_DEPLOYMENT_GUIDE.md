# SCRIPE Central Identity Federation — Deployment, Migration & Rollback Runbook

**Document Status:** Stage 6A Operator & Release Engineering Guide  
**Branch:** `feat/central-identity-federation`  
**Related Specs:** [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md) · [`SECURITY_REGRESSION_REPORT.md`](./SECURITY_REGRESSION_REPORT.md)

---

## 1. Production Origin, DNS & Certificate Topology

| Origin | Host Platform | Role & Edge Requirements |
|---|---|---|
| `https://auth.scripe.org` | Next.js (`SCRIPE-Frontend`) | Canonical Central Auth UI, `/sso/continue` workspace/2FA continuation, SCRIPE-as-IdP `/login` and `/authorize` consent UI. Must resolve to Next.js deployment with HTTPS/HSTS. |
| `https://api.scripe.org` | ASP.NET Core `API` (`SCRIPE-Backend`) | Authoritative `Identity` REST API, OpenIddict `/connect/*` + `/.well-known/*`, SAML IdP `/api/v1/auth/saml/*`, AND canonical external inbound callbacks (`GET /api/v1/auth/oidc/callback`, `POST /api/v1/auth/saml/acs/{providerId}`). Preserve trusted proxy `ForwardedHeaders` & Cloudflare origin checks. |
| `https://admin.scripe.org` & `https://{code}.admin.scripe.org` | Next.js (`SCRIPE-Frontend`) | Platform & tenant workspace apps; same-site with `api.scripe.org`; retains native password & `"admin.scripe.org"` Passkey login (`Decision 2`). |
| `https://{customDomain}` | Next.js (`SCRIPE-Frontend`) | Verified custom tenant domain (`TenantDomain.IsVerified = true`, tenant active & non-suspended). Uses Next.js `/api/auth/session/{establish,refresh,logout}` micro-relay (`__Host-scripe_refresh_token`) + direct CORS Bearer requests to `api.scripe.org`. |

> **Architecture Decision 1 Guarantee:** External IdP protocol callbacks remain on `https://api.scripe.org`; OpenIddict issuer (`https://api.scripe.org`), discovery (`/.well-known/openid-configuration`), JWKS (`/.well-known/jwks`), and SAML IdP metadata remain untouched. No new microservice or separate Identity DB is provisioned.

---

## 2. Database Migration Execution (Multi-DB Parity)

Apply the unified additive migration **`AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage`** (`cb373edb5`) **before** activating any `CentralFederation` feature flags. All changes are additive and zero-downtime safe:
- Adds `AdminPasskeys.RpId` (`nvarchar(253)` / `character varying(253)` / `VARCHAR2(253)`, SQL-backfilled to `'admin.scripe.org'` for all existing rows).
- Adds `AdminPasskeys.RegistrationOrigin` (`255`) and `WebAuthnChallenges.RpId` (`253`).
- Widens `Admins.TwoFactorSecret` and `Users.TwoFactorSecret` (`100` -> `512`) for DataProtection ciphertext storage (`MFA-02`).
- Replaces unfiltered `IX_AdminPasskeys_CredentialId` with an active-only unique index (`PK-01`):
  - **PostgreSQL:** `PostgreSql/20261123164517_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs` (`filter: "\"is_deleted\" = false"`, **verified 15/15 on `SCRIPE_UAT`**).
  - **SQL Server:** `SqlServer/20261123164542_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs` (`filter: "\"IsDeleted\" = 0"`).
  - **Oracle:** `Oracle/20261123164600_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs` (`CASE WHEN "IS_DELETED" = 0 THEN "CREDENTIAL_ID" END` — *verify against live Oracle instance before Oracle prod promotion*).

Execute via SCRIPE CLI:
```bash
scripe db status -m Identity
scripe db update -m Identity
```

---

## 3. Required Configuration & Secrets (Never Commit Values)

> **Security Startup Guard (`CentralFederationSecretValidator.cs`):** Outside `Development` and `Testing`, the API **fails closed at startup** if `Saml:SpBaseUrl` or `Saml:IdpEntityId` is missing/placeholder, if `SessionRelayHmacSecret` is placed in `appsettings.Production.json`, or if `EnableCustomDomainFirstPartySessionRelay = true` without a secret `>= 32` characters.

### 3.1 SCRIPE-Backend (`Host/API` Environment Variables / Secret Manager)

| Variable / Key | Required Value (Non-Dev) | Notes |
|---|---|---|
| `Tenancy__FrontendBaseUrl` | `https://admin.scripe.org` | Platform/admin workspace UI root |
| `Tenancy__AuthBaseUrl` | `https://auth.scripe.org` | Canonical Central Auth UI host |
| `OpenIddict__FrontendBaseUrl` | `https://auth.scripe.org` | Decoupled IdP interactive `/login` & `/authorize` UI target |
| `Saml__SpBaseUrl` | `https://api.scripe.org` | Explicit SAML SP callback/EntityId base (required outside Dev/Testing; `SEC-SAML-01`) |
| `Saml__IdpEntityId` | `https://api.scripe.org/api/v1/auth/saml/metadata` | Explicit SAML IdP EntityId (required outside Dev/Testing) |
| `Security__SigningCertificatePfxBase64` | `<base64-pfx-secret>` | SAML 2.0 IdP signing certificate (external secret provider only) |
| `Authentication__CentralFederation__SessionRelayHmacSecret` | `<CSPRNG secret >= 32 chars>` | **MUST match** FE `SCRIPE_SESSION_RELAY_HMAC_SECRET`; never commit into `appsettings.Production.json` (`23abe79` CLI sync) |
| `WebAuthn__RpId` | `admin.scripe.org` | Keep `admin.scripe.org` in initial rollout (`Decision 2`); `AllowedRpIds` includes `["admin.scripe.org", "scripe.org"]`; `AllowedOrigins` includes `https://auth.scripe.org` |

### 3.2 SCRIPE-Frontend (Next.js Server & Public Environment Variables)

| Variable | Value / Scope | Notes |
|---|---|---|
| `NEXT_PUBLIC_AUTH_URL` | `https://auth.scripe.org` | Enables `origin-routing.ts` & `useTenantResolution.ts` to treat `auth.scripe.org` as central platform auth origin |
| `NEXT_PUBLIC_APP_URL` | `https://admin.scripe.org` | Default admin portal origin |
| `NEXT_PUBLIC_API_URL` | `https://api.scripe.org/api` | Browser CORS API base URL |
| `SCRIPE_API_INTERNAL_URL` | `https://api.scripe.org/api` *(optional)* | Server-side upstream origin used by Next.js `/api/auth/session/*` relay (`resolveUpstreamUrl`) |
| `SCRIPE_SESSION_RELAY_HMAC_SECRET` | `<identical >= 32-char CSPRNG secret>` | Server-only Node runtime secret (never `NEXT_PUBLIC_*`) |

---

## 4. Safe Feature-Flag Staged Activation Sequence

All flags under `Authentication:CentralFederation` default to **`false`** in `appsettings.json` (`:440–448`), `appsettings.Production.json` (`:342–350`), and all `*.example.json` templates (`appsettings.Development.json:42–50` sets federation flags `true` while locking `EnableCentralNativeAndPasskeyMigration: false`).

Enable production capabilities incrementally in this exact order:

1. **Master Toggle & Dynamic Origin Trust:**
   - Set `Authentication__CentralFederation__Enabled=true`
   - Set `Authentication__CentralFederation__EnableDynamicVerifiedDomainCorsAndCsrf=true`
   - *Verify:* `scripe health --ready`, CORS preflight from `https://auth.scripe.org` and an active verified custom domain succeeds; suspended/unverified domain returns `403`.
2. **Unified SHA-256 Handoff & SCRIPE-as-IdP Decoupling:**
   - Set `Authentication__CentralFederation__EnableUnifiedHandoffTicket=true`
   - Set `Authentication__CentralFederation__DecoupleIdpInteractiveFrontendUrl=true`
   - *Verify:* `/connect/authorize` and `/api/v1/auth/saml/sso` redirect unauthenticated users to `https://auth.scripe.org/login` & `/authorize`, preserving `/.well-known/openid-configuration` untouched on `https://api.scripe.org`.
3. **Central OIDC `GET` Callback (with Grace Window for Legacy `POST`):**
   - Inform operators (or migrate global/tenant OIDC IdP apps) to register `https://api.scripe.org/api/v1/auth/oidc/callback` (displayed by `CallbackUrlCard.tsx`) alongside SAML ACS `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}`.
   - Set `Authentication__CentralFederation__EnableCentralOidcGetCallback=true`
   - Note: `POST /api/v1/auth/oidc/callback` remains available as fallback during customer redirect-URI migration.
4. **Custom-Domain First-Party Session Micro-Relay (`Non-2FA Custom Domains First`):**
   - Confirm identical `>= 32`-char secret in `Authentication__CentralFederation__SessionRelayHmacSecret` (BE) and `SCRIPE_SESSION_RELAY_HMAC_SECRET` (FE).
   - Set `Authentication__CentralFederation__EnableCustomDomainFirstPartySessionRelay=true`
   - **Operational Restriction:** Until the pre-custom-domain+2FA handoff ordering fix (`#227`/`#228` on `CompleteOidcWorkspaceSelection` / `Verify2FA`) lands, enable custom-domain SSO relay only for tenants without hybrid 2FA enabled on custom domains.
5. **Decision 2 Mandatory Lock:**
   - **KEEP `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false`** across all environments until the planned future `"scripe.org"` RP ID rollout is separately approved and scheduled.

---

## 5. External Cloud IdP Provisioning Pre-Requisite (Decision 4)

Because local/repo environments contain **zero** non-production OAuth2/OIDC or SAML IdP credentials (`IDENTITY_AS_BUILT_AUDIT.md §5`), before enabling Google, Microsoft Entra ID, GitHub, Apple, Facebook, or enterprise SAML sign-in in staging/production:
1. Provision real sandbox/production client IDs & secrets in external secret manager (`ExternalAuth__Google__*`, `ExternalAuth__Microsoft__*`, `ExternalAuth__GitHub__*`, or per-tenant encrypted `IdentityProvider` records).
2. Register `https://api.scripe.org/api/v1/auth/oidc/callback` (OIDC/OAuth2) and `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}` (SAML SP ACS) in each external IdP console.
3. Validate end-to-end live browser login, multi-workspace `/sso/continue`, account linking, and SAML error handling against the provisioned IdP.

---

## 6. Post-Deploy Smoke Checks & Instant Rollback

### 6.1 Post-Deploy Verification Checklist
- `GET https://api.scripe.org/.well-known/openid-configuration` & `/.well-known/jwks` return `200 OK` with `issuer = "https://api.scripe.org/"`.
- `GET https://auth.scripe.org/sso/continue` renders cleanly without redirect loops (`HTTP 200`).
- `GET https://portal.club.com/api/auth/session/establish` returns `405 Method Not Allowed` (`Allow: POST`), confirming relay routes are active without exposing GET side effects.
- Log into a workspace, click **Revoke All Other Sessions** on `/account/sessions`, hard-reload -> caller remains signed in; click **Sign Out** -> app session cleared while central `scripe.oidc.session` remains isolated for `"app"` scope.

### 6.2 Instant Zero-Downtime Rollback
- Because `AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage` is strictly additive and `TfaService` preserves plaintext fallback for pre-existing `TwoFactorSecret` rows, **no database rollback is needed** for configuration incidents.
- Toggle any regressed `Authentication__CentralFederation__*` flag back to `false` (or set `Authentication__CentralFederation__Enabled=false`) and restart/reload config:
  - `EnableDynamicVerifiedDomainCorsAndCsrf=false` -> reverts instantaneously to static `Cors:AllowedOrigins`.
  - `EnableUnifiedHandoffTicket=false` / `EnableCentralOidcGetCallback=false` -> reverts to legacy `POST /api/v1/auth/oidc/callback` and `CompleteSamlLoginCommand`.
  - `DecoupleIdpInteractiveFrontendUrl=false` -> reverts interactive IdP redirects to `Tenancy:FrontendBaseUrl`.
  - `EnableCustomDomainFirstPartySessionRelay=false` -> immediately causes `SessionRelayAuthenticator` to reject relay headers (`401 SESSION_RELAY_DISABLED`).
