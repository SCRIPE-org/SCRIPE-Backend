# SCRIPE Central Identity Federation — Real-Provider Integration & Setup Runbook

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document Status:** Code-Verified External Provider Setup & Live Readiness Runbook (Item 6 — Ready for Integration into [`CENTRAL_AUTH_DEPLOYMENT_GUIDE.md`](./CENTRAL_AUTH_DEPLOYMENT_GUIDE.md))  
**Branch:** `feat/central-identity-federation`  
**Owner:** `fed-architect` (Identity & Federation Architect)  
**Companion Docs:** [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md) · [`CENTRAL_AUTH_DEPLOYMENT_GUIDE.md`](./CENTRAL_AUTH_DEPLOYMENT_GUIDE.md) · [`IDENTITY_AS_BUILT_AUDIT.md`](./IDENTITY_AS_BUILT_AUDIT.md)

> **STRICT VERIFICATION INTEGRITY BOUNDARY:**  
> This runbook records **only directly observed live probes and exact verified source code**. Public OIDC discovery, JWKS retrieval, OAuth2 endpoint reachability, and SCRIPE DNS/TLS checks were executed unmocked against live internet hosts. **No live end-to-end third-party cloud sign-in (Google, Microsoft Entra, GitHub, Apple, Facebook, or external SAML IdP) has been claimed**, because real sandbox client credentials, `auth.scripe.org` DNS/TLS, and production `api.scripe.org` proxy-header trust remain externally blocked (cataloged in Section 1).

---

## 1. Live Unmocked Readiness Audit & External Blockers

### 1.1 Live Public Provider Discovery & Endpoint Validation (Executed Unmocked)

| Provider | Live Endpoint Probed | Observed HTTP | Key Metadata Verified Against SCRIPE Code | Compatibility Status |
|---|---|---|---|---|
| **Google OIDC** | `https://accounts.google.com/.well-known/openid-configuration` + JWKS (`https://www.googleapis.com/oauth2/v3/certs`) | `200` / `200` | `issuer = "https://accounts.google.com"`, `authorization_endpoint = https://accounts.google.com/o/oauth2/v2/auth`, `token_endpoint = https://oauth2.googleapis.com/token`, `userinfo_endpoint = https://openidconnect.googleapis.com/v1/userinfo`, `code_challenge_methods_supported` includes `S256`, `scopes_supported` includes `openid email profile`, JWKS = `2` keys | **Discovery + JWKS PASS** (Login blocked on Client ID/Secret) |
| **Microsoft Entra ID (`common` v2.0)** | `https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration` + JWKS (`.../common/discovery/v2.0/keys`) | `200` / `200` | `issuer = "https://login.microsoftonline.com/{tenantid}/v2.0"` (templated issuer matched by `OidcClientService.Tokens.cs:52-82` via token `tid`), `authorization_endpoint = .../common/oauth2/v2.0/authorize`, `token_endpoint = .../common/oauth2/v2.0/token`, `userinfo_endpoint = https://graph.microsoft.com/oidc/userinfo`, `scopes_supported` includes `openid email profile`, JWKS = `7` keys | **Discovery + JWKS PASS** *(see Catch B below for `{tenant-id}` in `Test Connection`)* |
| **Microsoft Entra ID (`organizations` v2.0)** | `https://login.microsoftonline.com/organizations/v2.0/.well-known/openid-configuration` + JWKS | `200` / `200` | `issuer = "https://login.microsoftonline.com/{tenantid}/v2.0"`, JWKS = `5` keys | **Discovery + JWKS PASS** (Login blocked on Entra App Registration) |
| **GitHub OAuth2** | `GET /login/oauth/authorize`, `GET` & `POST /login/oauth/access_token`, `GET api.github.com/user`, `GET api.github.com/user/emails` (`User-Agent: SCRIPE-SSO/1.0`) | `302`, **`404`**, `401`, `401` | Authorize (`302`), UserInfo (`401`), and `/user/emails` (`401`) respond as expected. **LIVE CATCH A:** GitHub returns `HTTP 404` on bare `GET` (and client-less `POST`) to `https://github.com/login/oauth/access_token` | **Authorize/UserInfo PASS · `Test Connection` FALSE-FAILS (`404`) on Token URL** *(see Section 1.3)* |
| **Apple OIDC** | `https://appleid.apple.com/.well-known/openid-configuration` + JWKS (`https://appleid.apple.com/auth/keys`) | `200` / `200` | `issuer = "https://appleid.apple.com"`, `userinfo_endpoint = null`, JWKS = `3` keys (`scopes_supported` omits `profile`; uses `form_post` + ES256 client-secret JWT via `ExternalAuthService.Apple.cs` for `User`-only login) | **Discovery + JWKS PASS** (`User`-only social channel; blocked on Apple Developer Team/Key) |

### 1.2 Live SCRIPE Production DNS, TLS & Reverse-Proxy Readiness Audit

| Host | Live DNS Observed | Live HTTPS Probe Observed | Status & Required External Action |
|---|---|---|---|
| `scripe.org` | `A: 216.198.79.1` | `HTTP 308 -> https://www.scripe.org/` (`Vercel`) | **LIVE** |
| `admin.scripe.org` | `CNAME: 215c51dc93704f1b.vercel-dns-017.com` (`A: 64.29.17.1, 216.198.79.1`) | `HTTP 307 -> /login?redirect=%2F` (`Vercel`) | **LIVE** |
| **`auth.scripe.org`** | **`A: ENOTFOUND` · `CNAME: ENOTFOUND`** | **Connection failed (DNS missing)** | **EXTERNAL BLOCKER:** Provision Cloudflare DNS CNAME to Vercel + attach custom domain `auth.scripe.org` + TLS certificate |
| **`api.scripe.org`** | `A: 104.21.8.58, 172.67.138.153` (`Cloudflare`) | `/health`: `HTTP 401` (Cloudflare/origin guard); `/.well-known/openid-configuration`: **`HTTP 400 ID2083 ("This server only accepts HTTPS requests.")`**; `/api/v1/auth/saml/metadata`: `HTTP 200` emitting **`entityID="http://api.scripe.org/api/v1/auth/saml/metadata"`** | **CRITICAL PROXY BLOCKER:** Live host ignores `X-Forwarded-Proto: https` (see Section 1.3 Blocker #2) and has not yet deployed `feat/central-identity-federation` + `ForwardedHeaders` CIDRs |

### 1.3 Catalog of Verified Blockers & Live-Discovered Code Caveats

1. **External Blocker 1 — Missing `auth.scripe.org` DNS & Edge Attachment:** `auth.scripe.org` does not resolve publicly yet (`ENOTFOUND`). Cannot test live central `https://auth.scripe.org` routing or cookies until DNS + Vercel domain + HTTPS cert are provisioned.
2. **External Blocker 2 — Production `ForwardedHeaders` Ignoring `X-Forwarded-Proto: https` on `api.scripe.org`:**
   - `SCRIPE-Backend/src/Host/API/appsettings.json:72-78` configures `KnownProxies: []`, `KnownNetworks: []`, `ForwardLimit: 1`, `TrustLoopback: false`, and `appsettings.Production.json` has no `ForwardedHeaders` override.
   - `ForwardedHeadersConfiguration.cs:178-181` safely fails closed by adding `IPAddress.None` when no proxies/networks are configured — which causes live Render + Cloudflare traffic arriving over internal HTTP to stay `Request.Scheme == "http"`.
   - **Live Observed Symptom:** `GET https://api.scripe.org/.well-known/openid-configuration` fails with OpenIddict `HTTP 400 ID2083 ("This server only accepts HTTPS requests.")`, and live `/api/v1/auth/saml/metadata` emits `http://api.scripe.org/...`.
   - **Required Production Action:** Configure Render/Cloudflare trusted proxy CIDR networks (`ForwardedHeaders__KnownNetworks__0`, etc.) and `ForwardedHeaders__ForwardLimit=2` (Cloudflare -> Render edge -> Kestrel) in the production secret/environment store, AND deploy `Saml__SpBaseUrl=https://api.scripe.org` + `Saml__IdpEntityId=https://api.scripe.org/api/v1/auth/saml/metadata`.
3. **External Blocker 3 — No Non-Production Cloud IdP Credentials or Local Sandbox IdP Harness:**
   - Boolean local check confirms zero real Google, Microsoft Entra, GitHub, Apple, Facebook, or external SAML IdP credentials/certificates exist in `.env`, `appsettings.local.json`, or `dotnet user-secrets`.
   - `docker-compose.yml` / `docker-compose.monolith.yml` do not bundle a local Keycloak/Dex/SAML IdP container; `IdentityDevDataSeeder.ExternalAuth.cs` seeds placeholder rows (`google`, `microsoft`, `ahly-okta`, `falcon-entra`, `acfc-saml`) for UI/dev inspection only.
4. **Code-Verified Caveat A — GitHub `Test Connection` False `HTTP 404` (`TestIdentityProviderConnectionCommandHandler.SamlAndOAuth2.cs:35-44`):**
   - `TestOAuth2Async` probes `TokenEndpoint` with bare HTTP `GET` (`_probe.GetAsync(url, ct)`) and fails on `StatusCode is 404 or 410`.
   - Live probe verified GitHub returns `HTTP 404` for bare `GET` (and unauthenticated `POST`) on `https://github.com/login/oauth/access_token`, even though runtime `OidcClientService.Endpoints.cs:148-215` sends a valid `POST` with `client_id`, `client_secret`, `code`, `redirect_uri`, `code_verifier`, and `Accept: application/json`.
   - *Follow-up note for backend:* Update `TestOAuth2Async` to handle GitHub's `access_token` `GET -> 404` contract without weakening 404 detection for typoed URLs; until then, operators configuring GitHub should expect `Test Connection` to flag the token URL while live OAuth2 login still functions once real Client ID/Secret are saved.
5. **Code-Verified Caveat B — Entra `{tenant-id}` Placeholder in `Test Connection` (`TestIdentityProviderConnectionCommandHandler.cs:101-102` vs `OidcClientService.Endpoints.cs:97`):**
   - `WellKnownProviderGallery.tsx:76` pre-fills `https://login.microsoftonline.com/{tenant-id}/v2.0`. Runtime `OidcClientService` substitutes `{tenant-id}`/`{tenantid}` with `common`, whereas `TestIdentityProviderConnectionCommandHandler` probes `provider.Authority` verbatim without substitution. Operators **must** replace `{tenant-id}` with `common`, `organizations`, or their Entra Tenant GUID before clicking **Test Connection**.

---

## 2. Step-by-Step Infrastructure Setup: `auth.scripe.org` & `api.scripe.org`

### 2.1 Provision `https://auth.scripe.org` (DNS + Vercel + Next.js Env)
1. **Vercel Project (`SCRIPE-Frontend`):**
   - Add domain `auth.scripe.org` to the same Next.js production deployment serving `admin.scripe.org`.
2. **Cloudflare DNS:**
   - Create DNS `CNAME` record for `auth.scripe.org` pointing to the Vercel DNS target assigned for the project (matching `admin.scripe.org`'s Vercel CNAME pattern; confirm TLS certificate active in Vercel & Cloudflare).
3. **Next.js Production Environment Variables (`SCRIPE-Frontend`):**
   - `NEXT_PUBLIC_AUTH_URL=https://auth.scripe.org` (read by `src/core/common/origin-routing.ts:39,70,218` and `useTenantResolution.ts` so `isPlatformDomain("auth.scripe.org")` returns `true`).
   - `NEXT_PUBLIC_APP_URL=https://admin.scripe.org`
   - `NEXT_PUBLIC_API_URL=https://api.scripe.org/api` (also drives canonical callback URLs displayed in `CallbackUrlCard.tsx:27-45`).
   - `SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api` *(CRITICAL: keep pointed at `https://api.scripe.org` through Cloudflare so `GeoIp:RequireCloudflareOriginVerification=true` / `X-Scripe-Origin-Verify` at `appsettings.Production.json:26-28` passes; NEVER point directly at `scripe-backend.onrender.com` bypassing Cloudflare).*
   - `SCRIPE_SESSION_RELAY_HMAC_SECRET=<CSPRNG >= 32 chars>` *(server-only runtime secret; never `NEXT_PUBLIC_*`; must identically match backend `Authentication__CentralFederation__SessionRelayHmacSecret`; verified at `session-relay-hmac.ts:127-133`).*

### 2.2 Configure `https://api.scripe.org` (Cloudflare + Render + ASP.NET Core Env)
1. **Trusted Proxy Chain (`ForwardedHeaders` — resolves live `ID2083` blocker):**
   - Configure Render/Cloudflare trusted ingress CIDR networks via environment variables:
     - `ForwardedHeaders__Enabled=true`
     - `ForwardedHeaders__ForwardLimit=2` (Cloudflare edge -> Render load balancer -> Kestrel)
     - `ForwardedHeaders__KnownNetworks__0=<Render-Internal-Proxy-CIDR>` (plus Cloudflare/edge CIDR entries as required by Render's ingress architecture; never open `KnownProxies`/`KnownNetworks` unconditionally).
2. **Canonical Authority & Central Federation Configuration:**
   - `Tenancy__FrontendBaseUrl=https://admin.scripe.org`
   - `Tenancy__AuthBaseUrl=https://auth.scripe.org`
   - `OpenIddict__FrontendBaseUrl=https://auth.scripe.org`
   - `Saml__SpBaseUrl=https://api.scripe.org` *(CRITICAL: drives **both** SAML SP Entity ID / ACS base at `SamlClientService.Config.cs:65-67` **and** central OIDC `canonicalCallback` at `OidcClientController.cs:124-127`! Required outside Dev/Testing by `CentralFederationSecretValidator.cs:41-59`.)*
   - `Saml__IdpEntityId=https://api.scripe.org/api/v1/auth/saml/metadata` *(Required outside Dev/Testing by `CentralFederationSecretValidator.cs:61-71`.)*
   - `Security__SigningCertificatePfxBase64=<base64-pfx>` *(Required for SCRIPE-as-IdP SAML signing; also enables optional SP AuthnRequest signing when configured at `SamlClientService.Config.cs:163-170`.)*
   - `Authentication__CentralFederation__SessionRelayHmacSecret=<identical >= 32-char CSPRNG secret>` *(Fail-closed outside Dev/Testing when custom-domain relay flag is enabled; rejected if placed in `appsettings.Production.json` per `CentralFederationSecretValidator.cs:74-109`.)*
   - `GeoIp__OriginVerificationSecret=<Cloudflare transform-rule header secret matching X-Scripe-Origin-Verify>`
3. **CORS & WebAuthn Verification (Already Present in `appsettings.Production.json`):**
   - `Cors:AllowedOrigins` includes `"https://auth.scripe.org"` (`appsettings.Production.json:38`); active verified custom domains are resolved dynamically via `DynamicVerifiedCorsPolicyProvider` + `IVerifiedOriginEvaluator` when `EnableDynamicVerifiedDomainCorsAndCsrf=true`.
   - `WebAuthn:RpId` remains `"admin.scripe.org"` with `AllowedRpIds: ["admin.scripe.org", "scripe.org"]` and `AllowedOrigins` including `"https://auth.scripe.org"` (`appsettings.Production.json:486-500`).
   - **Decision 2 Lock:** Keep `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false` across every environment.
4. **Feature-Flag Activation Order:**
   - Apply EF migration `AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage` (`scripe db update -m Identity`) first.
   - Enable in order:
     1. `Authentication__CentralFederation__Enabled=true` + `EnableDynamicVerifiedDomainCorsAndCsrf=true`
     2. `EnableUnifiedHandoffTicket=true` + `DecoupleIdpInteractiveFrontendUrl=true`
     3. `EnableCentralOidcGetCallback=true` (after external IdP redirect URIs include `https://api.scripe.org/api/v1/auth/oidc/callback`)
     4. `EnableCustomDomainFirstPartySessionRelay=true` (after verifying paired HMAC secret on FE & BE; custom-domain + hybrid-2FA post-MFA handoff bridging in backend `2d8b207d0` + companion FE slice)
5. **Pre-IdP Live Smoke Verification (Must All Pass Before Onboarding Any External IdP):**
   - `GET https://api.scripe.org/.well-known/openid-configuration` -> **`HTTP 200`** with `"issuer": "https://api.scripe.org/"` (confirms `ForwardedHeaders` HTTPS reconstruction resolved `ID2083`).
   - `GET https://api.scripe.org/.well-known/jwks` -> **`HTTP 200`** with active signing keys.
   - `GET https://api.scripe.org/api/v1/auth/saml/metadata` -> **`HTTP 200`** with `entityID="https://api.scripe.org/api/v1/auth/saml/metadata"` (`https://`, never `http://`).
   - `GET https://auth.scripe.org/sso/continue` -> **`HTTP 200`** cleanly served by Next.js.

---

## 3. Code-Verified Provider Setup Guides

> **Two Separate Federation Surfaces — Do Not Cross-Wire:**
> 1. **Enterprise & Global Web SSO (`IdentityProvider` table — Admin & User web login):** Configured in Admin UI (`/settings/identity-providers` for tenant/platform scope, or `/platform/tenants/{tenantId}/identity-providers` for SuperAdmin tenant provisioning). Secrets are AES-encrypted in DB (`IdentityProvider.ClientSecretEncrypted`). Uses `GET https://api.scripe.org/api/v1/auth/oidc/callback` (OIDC/OAuth2) and `POST https://api.scripe.org/api/v1/auth/saml/acs/{encryptedProviderId}` (SAML).
> 2. **Legacy Built-in `User`-Only Mobile/SDK Social Login (`ExternalAuth:*` env vars):** `POST /api/v1/auth/user/login/{google,microsoft,apple,facebook}` via `ExternalAuthService*.cs` (`User` accounts only; rejects `AdminId` records). See Section 3.6.

### 3.1 Google / Google Workspace (Global or Tenant OIDC)

**External Console Steps (Google Cloud Console):**
1. Open Google Cloud Console -> **APIs & Services -> OAuth consent screen**.
   - Select **Internal** (Google Workspace tenant-only) or **External** (public/multi-tenant Google accounts).
   - Add scopes: `openid`, `email`, `profile`.
   - Add Authorized Domain: `scripe.org`.
2. Navigate to **APIs & Services -> Credentials -> + Create Credentials -> OAuth client ID**.
   - Application type: **Web application**.
   - **Authorized redirect URIs** (exact canonical URL — single entry serves `auth.scripe.org`, `admin.scripe.org`, `*.admin.scripe.org`, and all verified custom domains):
     - Production: `https://api.scripe.org/api/v1/auth/oidc/callback`
     - Local Dev (optional separate dev OAuth client): `http://localhost:5035/api/v1/auth/oidc/callback`
3. Copy **Client ID** and **Client Secret** (store only in SCRIPE's encrypted Identity Provider form; never commit to git).

**SCRIPE Admin Configuration (`/settings/identity-providers` -> Create -> Google Workspace):**

| Field | Exact Value | Code-Verified Behavior |
|---|---|---|
| `Slug` | `google` (or tenant-scoped e.g. `club-google`) | Unique per `(Slug, TenantId)` (`IdentityDbContext.Indexes.cs:87`) |
| `Protocol` | `oidc` | Uses discovery + JWKS signature validation (`OidcClientService.Tokens.cs`) |
| `Authority` | `https://accounts.google.com` | Verified live (`HTTP 200`, issuer exact match, `2` JWKS keys, PKCE `S256`) |
| `ClientId` / `ClientSecret` | `<Google OAuth Client ID>` / `<Google Client Secret>` | Sent via POST form to `https://oauth2.googleapis.com/token` alongside PKCE `code_verifier` (`OidcClientService.Endpoints.cs:157-176`) |
| `Scopes` | `openid email profile` | Ensures `sub`, `email`, `email_verified`, `name` in ID token |
| `RedirectUri` | *(Leave blank)* | Defaults automatically to canonical `https://api.scripe.org/api/v1/auth/oidc/callback` (`OidcClientController.cs:124-131`) |
| `ClaimMappingJson` | *(Leave blank or `{}`)* | Standard OIDC `sub`, `email`, `email_verified`, `name` read verbatim by `JsonWebTokenHandler` (`OidcClientService.Tokens.cs:15-19`) |
| `TrustIdpMfa` | `false` *(recommended)* | Google standard OIDC ID tokens do not assert standard `amr` (`mfa`/`hwk`/`otp`/`fido`); keeping `false` ensures SCRIPE `HybridMfaPolicy` enforces SCRIPE 2FA/Passkey when tenant `Require2FA = true` |

**Verification:** Click **Test Connection** -> expect `OIDC discovery document and JWKS verified.` (`authorization`, `token`, `jwks (2 keys)`, `userinfo`).

---

### 3.2 Microsoft Entra ID (Azure AD — Multi-Tenant or Single-Tenant OIDC)

**External Console Steps (Microsoft Entra Admin Center / Azure Portal):**
1. Go to **Microsoft Entra ID -> App registrations -> + New registration**.
   - Supported account types:
     - **Global SCRIPE Provider:** *"Accounts in any organizational directory (Any Microsoft Entra ID tenant - Multitenant)"* (use `organizations` authority) or *"Multitenant and personal Microsoft accounts"* (use `common` authority).
     - **Tenant-Specific Enterprise SSO:** *"Accounts in this organizational directory only (Single tenant)"* (use `<Directory (tenant) ID>` GUID).
   - **Redirect URI -> Platform: Web:**
     - Production: `https://api.scripe.org/api/v1/auth/oidc/callback`
     - Local Dev (separate app registration): `http://localhost:5035/api/v1/auth/oidc/callback`
2. Go to **Certificates & secrets -> + New client secret**, copy the secret **Value** (not Secret ID).
3. Go to **API permissions** and verify Microsoft Graph delegated permissions: `openid`, `email`, `profile` (plus `User.Read` if needed; `offline_access` is unnecessary for SCRIPE login).
4. **CRITICAL — Configure Verified Email Claims (`Token configuration -> + Add optional claim -> ID`):**
   - Enable **`email`** and **`xms_edov`** (*Email Domain Owner Verified*) on the **ID token**.
   - *Why (verified at `OidcClientService.ClaimHelpers.cs:46-52`):* SCRIPE requires `email_verified == "true"` OR `xms_edov == "true"` before permitting verified-email auto-linking (`ProcessOidcCallbackCommandHandler`). Microsoft Entra v2.0 ID tokens omit `email_verified` by default unless `xms_edov` is configured or the user is pre-linked via Sudo-gated `/account/security`!
   - Optional MFA pass-through: If enabling `TrustIdpMfa = true`, confirm Entra Conditional Access emits `amr` claims (`mfa`, `hwk`, `otp`, `swk`, or `fido` — exact allowlist at `OidcClientService.ClaimHelpers.cs:10-17`).

**SCRIPE Admin Configuration (`/settings/identity-providers` -> Create -> Microsoft Entra ID):**

| Field | Exact Value | Code-Verified Behavior |
|---|---|---|
| `Slug` | `microsoft` (or tenant slug e.g. `club-entra`) | Unique per `(Slug, TenantId)` |
| `Protocol` | `oidc` | OIDC + PKCE S256 + `nonce` |
| `Authority` | **Single-tenant:** `https://login.microsoftonline.com/<Entra-Tenant-GUID>/v2.0`<br>**Work/School multi-tenant:** `https://login.microsoftonline.com/organizations/v2.0`<br>**Work + Personal:** `https://login.microsoftonline.com/common/v2.0` | **DO NOT leave literal `{tenant-id}`** (breaks `Test Connection` per Caveat B). Runtime `OidcClientService.Tokens.cs:52-82` validates per-token `tid` against Microsoft's templated issuer `https://login.microsoftonline.com/{tenantid}/v2.0` |
| `ClientId` / `ClientSecret` | `<Application (client) ID>` / `<Client Secret Value>` | AES-encrypted in DB |
| `Scopes` | `openid email profile` | Standard OIDC v2.0 scopes (drop `offline_access` unless refresh tokens at Entra are explicitly needed) |
| `RedirectUri` | *(Leave blank)* | Uses canonical `https://api.scripe.org/api/v1/auth/oidc/callback` |
| `ClaimMappingJson` | *(Blank, or `{"sub":"oid","email":"email","name":"name"}` if preferring Entra `oid` over pairwise `sub`)* | Only keys `"sub"`, `"email"`, `"email_verified"`, `"name"`, `"preferred_username"` are read by `OidcClientService.ClaimHelpers.cs:131-145` |
| `TrustIdpMfa` | `true` *(only for tenant-managed Conditional Access)* / `false` *(for global multi-tenant `common`)* | Never trust `amr` globally from uncontrolled consumer/arbitrary tenants |

**Verification:** Click **Test Connection** -> expect `OIDC discovery document and JWKS verified.` (`7` keys on `common`, `5` keys on `organizations`).

---

### 3.3 GitHub (Pure OAuth2 + PKCE S256)

**External Console Steps (GitHub Developer Settings):**
1. Go to **GitHub Settings (or Organization Settings) -> Developer settings -> OAuth Apps -> New OAuth App**.
2. Set:
   - **Homepage URL:** `https://auth.scripe.org` (or `https://admin.scripe.org`)
   - **Authorization callback URL:** `https://api.scripe.org/api/v1/auth/oidc/callback` (Local Dev: `http://localhost:5035/api/v1/auth/oidc/callback`)
3. Copy **Client ID** and click **Generate a new client secret**.

**SCRIPE Admin Configuration (`/settings/identity-providers` -> Create -> GitHub):**

| Field | Exact Value | Code-Verified Behavior |
|---|---|---|
| `Slug` | `github` | Unique per `(Slug, TenantId)` |
| `Protocol` | `oauth2` | Pure OAuth2 (no `.well-known` discovery; uses `ResolveOAuth2IdentityAsync` at `OidcClientService.Claims.cs:102-157`) |
| `Authority` | `https://github.com` | Informational for OAuth2 |
| `AuthorizationEndpoint` | `https://github.com/login/oauth/authorize` | Verified live (`HTTP 302`) |
| `TokenEndpoint` | `https://github.com/login/oauth/access_token` | `OidcClientService.Endpoints.cs:175` sends `Accept: application/json` and inspects HTTP 200 `"error"` payload (`L200-209`) |
| `UserInformationEndpoint` | `https://api.github.com/user` | Verified live (`HTTP 401` unauthenticated); `OidcClientService.Claims.cs:241` sends `User-Agent: SCRIPE-SSO/1.0` (required by GitHub API) |
| `Scopes` | **`user:email read:user`** | **MANDATORY:** `OidcClientService.Claims.cs:137-148,188-233` ignores public `/user` email and calls `GET https://api.github.com/user/emails` to select the `verified: true` (`primary: true` preferred) address. Without `user:email`, email verification fails! |
| `RedirectUri` | *(Leave blank)* | Uses canonical `https://api.scripe.org/api/v1/auth/oidc/callback` |
| `ClaimMappingJson` | *(Leave blank)* | Automatically reads GitHub numeric `"id"` as subject (`L128`) and `"name"` / `"login"` as display name (`L155`) |
| `TrustIdpMfa` | `false` | `OidcClientService.Claims.cs:154` always sets `MfaSatisfied = false` for pure OAuth2 (bare access tokens carry no authentication-context proof) |

**Known `Test Connection` Note:** Until `TestOAuth2Async` (`TestIdentityProviderConnectionCommandHandler.SamlAndOAuth2.cs:35-44`) is updated for GitHub's `GET /login/oauth/access_token -> 404` behavior (Caveat A), **Test Connection** will report `HTTP 404` on `token`; saving the provider and testing live login works normally once valid Client ID/Secret are configured.

---

### 3.4 Tenant-Specific Enterprise OIDC (Okta, Auth0, Keycloak, JumpCloud, Duo, Cloudflare Access)

1. **Scope Selection & Tenant Isolation:**
   - **Tenant Admin self-service:** `/settings/identity-providers` (requires tenant SSO edition entitlement + permissions + Sudo elevation per `SUDO-02`).
   - **Platform SuperAdmin management:** `/platform/tenants/{tenantId}/identity-providers`.
   - **Tenant Login Mode (`GetEnabledIdentityProvidersQueryHandler`):**
     - `inherit`: displays global (`TenantId == null`) + tenant's own active IdPs.
     - `custom`: displays **strictly** the tenant's own IdPs (hides global social providers).
2. **External IdP Registration Values:**
   - Application Type: Web Application (Authorization Code + PKCE S256).
   - Sign-in Redirect URI: **`https://api.scripe.org/api/v1/auth/oidc/callback`**.
   - Confidential client (`ClientSecret` encrypted at rest) OR Public PKCE-only client (leave `ClientSecret` blank — `OidcClientService.Endpoints.cs:128-139` omits `client_secret` from the token POST when empty).
3. **SSRF & Network Requirements (`IdpConnectionProbe.cs:19-89`):**
   - `Authority`, `authorization_endpoint`, `token_endpoint`, `userinfo_endpoint`, and `jwks_uri` **must** use HTTPS over publicly routable IP addresses (blocks private/loopback/link-local CIDRs, `.localhost`/`.local`/`.internal`/`.lan`/`.corp`, embedded URL credentials, and HTTP redirects; 10s timeout; 1 MiB response cap).
4. **Supported `ClaimMappingJson` Keys (`OidcClientService.ClaimHelpers.cs:131-145`):**
   - Map non-standard IdP claim names onto SCRIPE's 5 exact standard keys:
     ```json
     {
       "sub": "sub",
       "email": "email",
       "email_verified": "email_verified",
       "name": "name",
       "preferred_username": "preferred_username"
     }
     ```
5. **Hybrid MFA Pass-Through (`TrustIdpMfa = true`):**
   - Honored only when the validated ID token includes an allowed `amr` value (`mfa`, `hwk`, `otp`, `swk`, `fido`) OR `acr` value containing `mfa`, `2fa`, `multifactor`, `multi-factor`, or exact `phr` / `phrh` (`OidcClientService.ClaimHelpers.cs:10-19,54-68`).
   - When `TrustIdpMfa = false` (or the IdP asserts password-only), SCRIPE triggers its own MFA step (`Verify2FACommand` / `VerifyUser2FACommand`) on `https://auth.scripe.org/sso/continue` and hands off post-MFA via `PostMfaHandoffHelper` (`2d8b207d0`) back to the verified tenant/custom-domain origin.

---

### 3.5 Tenant-Specific & Global Enterprise SAML 2.0 (SP Mode)

SCRIPE implements **SP-Initiated SAML 2.0** (`ITfoxtec.Identity.Saml2`: HTTP-Redirect `AuthnRequest` -> HTTP-POST signed `Response`). Unsolicited IdP-initiated assertions are **always rejected** (`SamlClientService.cs:129-146,183-198` require single-use server `RelayState` ticket + `InResponseTo == ticket.Nonce`).

**Two-Step Setup Procedure (`CallbackUrlCard.tsx:139-148`):**
1. **Step A — Create Provider in SCRIPE First to Obtain the Encrypted ACS URL:**
   - Open `/settings/identity-providers` -> **Create -> SAML 2.0**.
   - Enter:
     - `Protocol`: `saml`
     - `SamlIdpEntityId`: Exact `<EntityDescriptor entityID="...">` URI from the enterprise IdP's metadata XML (validated case-sensitively against assertion `Issuer` at `SamlClientService.cs:200-215`).
     - `SamlSsoUrl`: IdP HTTP-Redirect Single Sign-On HTTPS URL (`SamlClientService.Config.cs:98-111`).
     - `SamlCertificate`: Pinned public X.509 signing certificate (PEM `-----BEGIN CERTIFICATE-----...` or Base64 DER; **mandatory** — unsigned assertions are never accepted).
     - `TrustIdpMfa`: `true` if trusting SAML `AuthnContextClassRef` (`SamlAuthnContextClassifier.cs:13-70`: honors `MobileTwoFactorContract`, `TimeSyncToken`, `SmartcardPKI`, `Smartcard`, `X509`, `PGP`, `TLSClient`, or URIs containing `mfa`/`multifactor`/`twofactor`/`otp`/`fido`/`hwk`/`swk`; `Kerberos` and `IntegratedWindowsAuthentication` **never** satisfy MFA).
   - Save the provider (Sudo-protected). Re-open the saved provider detail card (`CallbackUrlCard.tsx:107-137`) and copy the generated **SAML ACS URL**.
2. **Step B — Register SCRIPE SP Values in the Enterprise IdP (Okta / Entra SAML / ADFS / Ping / OneLogin):**
   - **ACS URL (Single Sign-On URL / Reply URL):** `https://api.scripe.org/api/v1/auth/saml/acs/{encryptedProviderId}` (copied from SCRIPE UI)
   - **SP Entity ID / Audience URI (Identifier):** `https://api.scripe.org` *(exact value of `Saml:SpBaseUrl` at `SamlClientService.Config.cs:65-67,143,158`)*
   - **Response Binding:** HTTP-POST
   - **Signing:** Sign Assertion (and/or Response) with the exact X.509 certificate pasted into SCRIPE `SamlCertificate`.
   - **NameID & Required Attributes (`SamlClientController.Helpers.cs:15-26,175-180`):**
     - `NameID` (stable immutable subject identifier; or email if persistent)
     - Email attribute under any recognized URI/name: `http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress`, `email`, `mail`, `emailaddress`, `urn:oid:0.9.2342.19200300.100.1.3`, or `urn:oid:1.2.840.113549.1.9.1`.
   - **Optional AuthnRequest Signature Verification:** If the IdP requires signed SP `AuthnRequest`s, configure `Security__SigningCertificatePfxBase64` on `api.scripe.org` (`SamlClientService.Config.cs:163-170`) and upload its matching public cert to the IdP.
3. **Global SAML (`TenantId == null`) Security Constraint (`SEC-SAML-01`):**
   - Per `AuthenticateExternalSamlUserCommandHandler.GlobalDiscovery.cs:24-160`, an unlinked first-time admin signing in through a **Global** SAML provider is auto-linked ONLY if their email domain matches an active verified `TenantDomain` belonging to that tenant (or they pre-linked via Sudo-gated `/account/security`). Tenant-scoped SAML providers (`TenantId != null`) auto-link only within their own tenant.
4. **Verification:** Click **Test Connection** -> `TestSamlAsync` validates X.509 parsing, `NotBefore`/`NotAfter` validity (warns `<= 30 days` before expiry), and HTTPS reachability of `SamlSsoUrl`.

---

### 3.6 Built-In Mobile / `User`-Only Social Login (`ExternalAuth:*` — Reference Only)

Used **exclusively** by `POST /api/v1/auth/user/login/{provider}` (`UserAuthController` -> `ExternalLoginCommandHandler` -> `ExternalAuthService*.cs`) for native/mobile `User` SDK token verification (never Admins):
- `ExternalAuth__Google__ClientId` / `ExternalAuth__Google__ClientSecret` (validates ID token via `oauth2.googleapis.com/tokeninfo` + audience match)
- `ExternalAuth__Microsoft__ClientId` / `ExternalAuth__Microsoft__ClientSecret` / `ExternalAuth__Microsoft__TenantId` (`common` default; validates JWKS + `{tid}:{oid}` + nOAuth defense)
- `ExternalAuth__Apple__ClientId` / `ExternalAuth__Apple__TeamId` / `ExternalAuth__Apple__KeyId` (validates Apple JWKS)
- `ExternalAuth__Facebook__AppId` / `ExternalAuth__Facebook__AppSecret` (validates via `graph.facebook.com/debug_token`)

---

## 4. Post-Provisioning Live Unmocked Verification Protocol

Once **Blockers 1–3** (Section 1.3) are cleared in staging/production, execute these unmocked end-to-end tests in order before declaring live cloud IdP sign-off:

1. **Edge & Protocol Smoke:** Verify `/.well-known/openid-configuration` (`200`, `https://api.scripe.org/`), `/.well-known/jwks` (`200`), `/api/v1/auth/saml/metadata` (`200`, `https://` Entity ID), and `https://auth.scripe.org/sso/continue` (`200`).
2. **Per-Provider Connection Probe:** Run **Test Connection** in `/settings/identity-providers` for Google, Microsoft Entra (`common`/`organizations`/`<GUID>`), Enterprise OIDC, and Enterprise SAML (recording expected Caveat A on GitHub until `TestOAuth2Async` patch ships).
3. **Live Browser Sign-In Matrix (Each Configured Provider):**
   - Initiate from `https://admin.scripe.org`, `https://{code}.admin.scripe.org`, and a verified custom domain `https://{customDomain}` with deep-link `?redirect=/account/security`.
   - Confirm browser redirects through external IdP -> `GET https://api.scripe.org/api/v1/auth/oidc/callback` (or `POST /api/v1/auth/saml/acs/{id}`) -> `302` with opaque single-use `?code=&state=` (zero tokens in URL, zero `codeVerifier` in browser `sessionStorage`).
   - Confirm multi-workspace accounts land on `https://auth.scripe.org/sso/continue`, select workspace, pass hybrid 2FA if required (`PostMfaHandoffHelper`), and return cleanly to verified `returnOrigin + returnPath`.
   - On custom domain: verify `__Host-scripe_refresh_token` (`HttpOnly; Secure; SameSite=Lax`) is set first-party via `/api/auth/session/establish`, survives hard reload via `/api/auth/session/refresh` with **zero `api.scripe.org` cookies**, and clears cleanly on `/api/auth/session/logout` (`logoutScope: "app"` preserving `scripe.oidc.session`; `"central"` clearing both).
4. **Sudo Account Linking & Negative Tests:**
   - Link & unlink an external provider from `/account/security` (requires Sudo step-up; `Purpose = "link"` issues zero new session tokens; unlinking sole sign-in factor is refused).
   - Cancel login at the external IdP (`error=access_denied`) -> verify clean sanitized redirect banner with zero raw `error_description` reflection.
   - Verify unverified email / mismatched subject (`SSO_SUBJECT_MISMATCH`) fails closed.
