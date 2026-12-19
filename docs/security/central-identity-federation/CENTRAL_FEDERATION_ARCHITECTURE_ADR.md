# ADR: SCRIPE Central Identity Federation & Multi-Domain Session Architecture

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document Status:** Target Architecture Specification (`DECIDED` — Stage 2)  
**Branch:** `feat/central-identity-federation`  
**Owner:** `fed-architect` (Identity & Federation Architect)  
**Companion Audit:** [`IDENTITY_AS_BUILT_AUDIT.md`](./IDENTITY_AS_BUILT_AUDIT.md)  
**Target Modules:** `SCRIPE-Backend` (`Identity` + `API` security pipeline) & `SCRIPE-Frontend` (`auth` + custom-domain session micro-relay)

---

## 1. Decision Context & Founder Guardrails (Verbatim Compliance)

This Architecture Decision Record codifies Founder Decisions 1–4 and closes verified gaps `GAP-01` through `GAP-05` documented in [`IDENTITY_AS_BUILT_AUDIT.md`](./IDENTITY_AS_BUILT_AUDIT.md):

1. **Decision 1 — Canonical Auth Topology & Zero Infrastructure Bloat (`DECIDED`):**
   - Establish **`https://auth.scripe.org`** as the canonical Next.js Central Auth UI origin (`Tenancy:AuthBaseUrl` + `OpenIddict:FrontendBaseUrl`).
   - Reuse the existing ASP.NET Core **`Identity` module** and **`API` host** (`https://api.scripe.org`) — **no new microservice and no separate Identity database**.
   - **Retain external protocol callbacks directly on `https://api.scripe.org`** (`GET /api/v1/auth/oidc/callback` and `POST /api/v1/auth/saml/acs/{providerId}`). *Routing Evidence:* `api.scripe.org` and `auth.scripe.org` share `scripe.org` eTLD+1 (`same-site`), keeping external IdP callbacks on `api.scripe.org` avoids Next.js proxy forwarding of `application/x-www-form-urlencoded` SAML responses, double-hop `ForwardedHeaders` rewrites, and cold-start overhead on token backchannel calls while giving operators a single permanent redirect URI (`https://api.scripe.org/api/v1/auth/oidc/callback` / `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}`).
   - **Keep SCRIPE-as-IdP contracts untouched:** OpenIddict issuer (`https://api.scripe.org`), discovery (`/.well-known/openid-configuration`), JWKS (`/.well-known/jwks`), `/connect/authorize`, `/connect/token`, SAML IdP `/api/v1/auth/saml/sso`, and `/api/v1/auth/saml/metadata` stay unchanged; only decouple `OpenIddict:FrontendBaseUrl` from `Tenancy:FrontendBaseUrl` (`OidcLoginController.cs:68–73`, `OidcServerController.cs:196–200`) to point interactive login/consent UI at `https://auth.scripe.org`.
   - **Minimal secure first-party custom-domain session establishment:** Avoid both third-party cookies on `api.scripe.org` (which Safari ITP / privacy browsers block on custom domains like `https://portal.club.com`) AND broad BFF proxy bloat across domain APIs. Use direct CORS bearer API calls plus **only 3 same-origin Next.js session relay endpoints** (`/api/auth/session/{establish,refresh,logout}`) exclusively for verified external custom domains.
   - **Dynamic verified custom-domain CORS & CSRF lookup:** Replace startup-static `Cors:AllowedOrigins` matching in `CorsConfiguration` and `CsrfMiddleware` with a shared cached `IVerifiedOriginEvaluator` backed by `ITenantDomainRepository`.

2. **Decision 2 — Incremental Centralization & WebAuthn RP ID Preservation (`DECIDED`):**
   - **Initial centralization scope:** Centralize **External Federation (OIDC, OAuth2, SAML) + Secure Session Handoff** (plus SCRIPE-as-IdP login/consent UI on `auth.scripe.org`). **Do NOT auto-migrate native password or WebAuthn passkey login** off existing workspace origins (`admin.scripe.org`, `{code}.admin.scripe.org`) initially.
   - Specify an explicit, non-breaking **WebAuthn RP ID compatibility & migration plan** across `admin.scripe.org`, `auth.scripe.org`, `scripe.org`, and custom domains (`Section 6`).

3. **Decisions 3 & 4 — Unified Atomic Federation Handoff, Logout Separation, Multi-Tab Isolation & Safe Rollback (`DECIDED`):**
   - Unify OIDC/OAuth2 and SAML callback completion through one atomic, SHA-256-hashed, single-use `ExternalAuthHandoffTicket` preserving verified `returnOrigin`, `returnPath`, `tenantId`, `tenantCode`, `purpose`, and `staySignedIn`.
   - Split app-local logout vs. central SSO logout cleanly (`OidcSession` separation), enforce cross-tab / multi-principal state isolation, and protect every cutover behind granular feature flags with dual-callback transition support.

---

## 2. Target Origin Matrix & Protocol Topology

| Origin | Role | Auth & Session Mechanism | Cookie / Storage Boundary |
|---|---|---|---|
| `https://auth.scripe.org` | Canonical Central Auth & Consent UI (`SCRIPE-Frontend`) | Central Enterprise SSO initiation/continue (workspace picker, hybrid MFA), SCRIPE-as-IdP `/login` & `/authorize` consent | Same-site (`scripe.org`) with `api.scripe.org`; hosts central `OidcSession` bridge UX |
| `https://api.scripe.org` | Canonical Identity, Federation & API Host (`SCRIPE-Backend`) | External callbacks (`GET /api/v1/auth/oidc/callback`, `POST /api/v1/auth/saml/acs/{id}`), OpenIddict (`/connect/*`, `/.well-known/*`), SAML IdP, REST APIs | Issues `scripe_refresh_token` & `scr.oidc.session` for `scripe.org` apps; redeems handoff tickets for all origins |
| `https://admin.scripe.org` & `https://{code}.admin.scripe.org` | Platform & Tenant Subdomain Workspaces (`SCRIPE-Frontend`) | Same-site refresh cookies with `api.scripe.org`; retains native password & `"admin.scripe.org"` passkey login in initial release (`Decision 2`) | Direct browser -> `api.scripe.org` CORS + `credentials: "include"`; receives `ExternalAuthHandoffTicket` for federated sign-in/linking |
| `https://{customDomain}` (e.g. `https://portal.club.com`) | Verified Tenant Custom Domain (`ITenantDomainRepository`) | Direct browser -> `api.scripe.org` Bearer API calls via dynamic CORS; **same-origin micro-relay** (`/api/auth/session/*`) for refresh cookie | `__Host-scripe_refresh_token` (`HttpOnly; Secure; SameSite=Lax; Path=/`) first-party on `{customDomain}`; **zero 3rd-party cookies** |

```mermaid
flowchart TD
    IdP["External IdP\n(Google / Entra / Okta / GitHub / SAML)"]
    AuthUI["https://auth.scripe.org\nCentral Auth & Consent UI"]
    ApiHost["https://api.scripe.org\nIdentity Module + Callbacks + IdP Server"]
    ScripeApp["https://{code}.admin.scripe.org\nSame-Site Tenant App"]
    CustomApp["https://portal.club.com\nVerified Custom Domain App"]
    Relay["/api/auth/session/*\n3-Route Micro-Relay"]

    AuthUI -- "1. POST /auth/oidc/challenge\n(returnOrigin, returnPath, tenantId, purpose)" --> ApiHost
    ApiHost -- "2. Redirect to IdP" --> IdP
    IdP -- "3. GET /api/v1/auth/oidc/callback\nor POST /api/v1/auth/saml/acs/{id}" --> ApiHost
    ApiHost -- "4a. Needs workspace / 2FA:\n302 ?code&state" --> AuthUI
    ApiHost -- "4b. Same-site handoff:\n302 /sso/callback?code&state" --> ScripeApp
    ApiHost -- "4c. Custom-domain handoff:\n302 /sso/callback?code&state" --> CustomApp
    CustomApp -- "5. Same-origin POST\n{code, state}" --> Relay
    Relay -- "6. S2S POST /auth/sso/handoff" --> ApiHost
    CustomApp -. "7. Direct Bearer JWT API calls\n(Dynamic Verified CORS)" .-> ApiHost
```

---

## 3. Solutions for `GAP-01` & `GAP-04`: Central OIDC Callback & Unified `ExternalAuthHandoffTicket`

### 3.1 Canonical Backend `GET /api/v1/auth/oidc/callback` (`GAP-01`)
1. **New Endpoint:** Add `[HttpGet("callback")]` alongside existing `[HttpPost("callback")]` (retained behind deprecation grace toggle for legacy callers) on `OidcClientController` (`https://api.scripe.org/api/v1/auth/oidc/callback`).
   - Reads `code`, `state`, `error`, `error_description` from query string (supports optional `form_post` response mode via paired handler if needed later).
   - Consumes the server-side `ExternalAuthStateTicket` via `ExternalAuthStateStore` (`SHA-256` key + `TryAddAsync` replay guard) — using `ticket.CodeVerifier`, `ticket.Nonce`, `ticket.RedirectUri`, `ticket.IdentityProviderId`, `ticket.Purpose`, and `ticket.LinkAdminId` **entirely from server cache**, never trusting browser `sessionStorage`.
   - `OidcClientService.CreateChallengeAsync` drops dependence on browser-held `CodeVerifier` / `State` when `EnableCentralOidcGetCallback` is active (`OidcChallengeResultDto` no longer requires client `sessionStorage` writes).
   - `CallbackUrlCard.tsx` and `TenantIdentityProviderDialog.tsx` switch their displayed redirect URI to canonical `https://api.scripe.org/api/v1/auth/oidc/callback` (and `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}` for SAML).

### 3.2 Expanded `ExternalAuthStateTicket` & Unified `ExternalAuthHandoffTicket` (`GAP-04`)
1. **Expand `ExternalAuthStateTicket`** (in `Identity.Application/Abstractions/ExternalAuthStateTicket.cs`) for both OIDC initiation and SAML `GET /api/v1/auth/saml/login`:
   - Existing fields: `Protocol`, `IdentityProviderId`, `Purpose` (`login` | `link`), `Nonce`, `CodeVerifier`, `RedirectUri`, `LinkAdminId`, `LinkTenantId`, `ReturnOrigin`, `CreatedAtUtc`.
   - **New server-validated fields:**
     - `ReturnPath`: relative path only (`UrlSafety` validated at initiation — rejects `//`, absolute URLs, `\`, control chars; defaults to `"/"` or `"/account/security"` when `Purpose == "link"`).
     - `TargetTenantId` (`Guid?`) & `TargetTenantCode` (`string?`): resolved tenant hint from originating domain or explicit workspace selection.
     - `StaySignedIn` (`bool`): persisted before leaving for external IdP so SAML/OIDC honor user preference.
     - `ExpectedPrincipalType` (`"admin"` | `"user"`).
2. **Replace `saml-login-code:{code}` and client-side OIDC token returns with unified `IExternalAuthHandoffStore` + `ExternalAuthHandoffTicket`:**
   - **Storage Security (fixes `CompleteSamlLoginCommandHandler` `GAP-04` race & unhashed keys):**
     - Generate `code` (256-bit `RandomNumberGenerator`, base64url) + `state` (256-bit `RandomNumberGenerator`, base64url).
     - Cache payload under **`auth:ext-handoff:{SHA256(code)}`** with **120-second absolute TTL**.
     - On `POST /api/v1/auth/sso/handoff` (`RedeemExternalAuthHandoffCommand`):
       1. Validate non-empty `Code` + `State`.
       2. Read `ticket` from `auth:ext-handoff:{hash}`.
       3. Verify `CryptographicOperations.FixedTimeEquals(ticket.State, request.State)` **before** marking/returning; **always** atomically claim **`auth:ext-handoff-used:{hash}` via `TryAddAsync(..., 120s)`** BEFORE returning any payload (matching `ExternalAuthStateStore`'s single-use invariant — concurrent identical requests cannot redeem twice!).
       4. Delete `auth:ext-handoff:{hash}`.
   - **Unified `ExternalAuthHandoffTicket` Contract:**
     - `HandoffState`, `Protocol` (`oidc`/`oauth2`/`saml`), `Purpose` (`login` | `link` — **authoritative**, removing frontend trust in `sessionStorage["sso_linking"]`), `ReturnOrigin`, `ReturnPath`, `TargetTenantId`, `TargetTenantCode`, `StaySignedIn`, `ExpectedLinkAdminId`.
     - **Outcome state (mutually exclusive):**
       - `Linked = true` (`ProviderName`, `Email`) when `Purpose == "link"` (zero tokens minted!).
       - `RequiresWorkspaceSelection = true` + `WorkspaceSelectionToken` (migrate `sso-login-selection` cache key to SHA-256 hashed `auth:ext-ws-select:{sha256}` + atomic `TryAddAsync` guard) + `AvailableWorkspaces`.
       - `Requires2FA = true` + `TwoFactorPendingToken`.
       - Authenticated tokens (`AccessToken`, `RefreshToken`, `ExpiresAt`, `PrincipalType`, `SubscriptionStatus`, `GracePhase`, `EditionName`, `MustChangePassword`, `RequireMfaEnrollment`).
   - **SAML Parity Fix:** Update `AuthenticateExternalSamlUserCommandHandler.cs:125` so when `provider.TenantId == null` (Global SAML) and `ticket.TargetTenantId == null`, it calls `FindByEmailAcrossTenantsAsync` (instead of `GetByEmailAsync(email, null)`) and populates `RequiresWorkspaceSelection` symmetrically with OIDC!
   - **IdP-Redirect Error Safety:** If the IdP returns an error (`access_denied`, unverified email, domain mismatch), `GET /api/v1/auth/oidc/callback` and `POST /saml/acs` redirect to verified `{ticket.ReturnOrigin}/sso/callback?error_code=<safe_enum>&state=...` (or central `auth.scripe.org` login with sanitized error key — **never** raw IdP error strings or stack details).

### 3.3 Unified Handoff Sequence (Cross-Domain Login, Workspace/MFA Continuation & Linking)

```mermaid
sequenceDiagram
    autonumber
    participant Browser as Browser (portal.club.com / auth.scripe.org)
    participant Relay as Custom Domain Micro-Relay (/api/auth/session/*)
    participant API as api.scripe.org (Identity Module)
    participant IdP as External IdP (OIDC / SAML)

    Browser->>API: POST /api/v1/auth/oidc/challenge {providerId, returnOrigin, returnPath, tenantId}
    API-->>API: Validate returnOrigin (ExternalRedirectUriValidator) + sanitize returnPath
    API-->>API: Persist SHA-256 ExternalAuthStateTicket (Verifier, Nonce, Purpose, Origin, Path)
    API-->>Browser: { authorizationUrl } (no CodeVerifier needed in browser)
    Browser->>IdP: Navigate to authorizationUrl
    IdP->>API: GET /api/v1/auth/oidc/callback?code=...&state=...
    API-->>API: Atomic ExternalAuthStateStore consume + PKCE exchange + claims verify
    alt Multi-workspace or 2FA challenge needed
        API-->>API: Mint SHA-256 ExternalAuthHandoffTicket (Outcome: Workspace / 2FA)
        API-->>Browser: 302 https://auth.scripe.org/sso/continue?code=...&state=...
        Browser->>API: Complete workspace selection / 2FA on auth.scripe.org
        API-->>API: Mint final ExternalAuthHandoffTicket (Issued Session, ReturnOrigin, ReturnPath)
    end
    API-->>Browser: 302 {ReturnOrigin}/sso/callback?code=...&state=...
    alt Same-site (admin.scripe.org / *.admin.scripe.org)
        Browser->>API: POST /api/v1/auth/sso/handoff {code, state} (credentials: include)
        API-->>Browser: CookieAuthMiddleware sets scripe_refresh_token; JSON returns accessToken + returnPath
    else Verified Custom Domain (portal.club.com)
        Browser->>Relay: POST /api/auth/session/establish {code, state}
        Relay->>API: S2S POST /api/v1/auth/sso/handoff {code, state} + Relay HMAC header
        API-->>Relay: AccessToken JSON + Set-Cookie scripe_refresh_token (stripped from JSON)
        Relay-->>Browser: Set-Cookie __Host-scripe_refresh_token (1st-party Lax) + AccessToken + returnPath
    end
```

---

## 4. Solution for `GAP-02`: Dynamic Verified Custom-Domain CORS & CSRF Lookup

1. **Unified Async Origin Evaluator (`IVerifiedOriginEvaluator`):**
   - Extract a single shared service injected by both CORS and CSRF middleware (zero duplicated parsing/lookup logic):
     1. Fast path: `CorsOriginValidator.IsAllowed(origin, corsSettings.AllowedOrigins, isDevOrTesting)` returns `true` immediately for static core domains (`scripe.org`, `*.admin.scripe.org`, `auth.scripe.org`, Dev `localhost`) — **0 DB/cache queries**.
     2. Custom-domain path: validate strict origin syntax (`Uri`, `https` required outside Dev/Testing, no userinfo/path/query/trailing slash, default port normalized).
     3. Query negative + positive cache (`auth:trusted-origin:{host}`, 120s TTL) backed by `ITenantDomainRepository.GetByDomainAsync(host)`: returns `true` **only when** `domain is not null && domain.IsVerified && domain.Tenant?.IsActive == true && !domain.IsDeleted`. Fail closed on missing/unverified/suspended tenants or cache errors.
     4. Publish cache invalidation from `VerifyTenantDomainCommandHandler`, `AddTenantDomainCommandHandler`, `UpdateTenantDomainCommandHandler`, and domain delete/tenant suspension handlers so newly verified custom domains activate immediately and revoked domains stop validating cleanly.
2. **Async CORS Policy Provider (`DynamicVerifiedCorsPolicyProvider : ICorsPolicyProvider`):**
   - Registered in `CorsConfiguration.cs` replacing synchronous static-array `CorsOriginValidator` evaluation.
   - Evaluates `context.Request.Headers.Origin` via `await _originEvaluator.IsTrustedOriginAsync(origin, ct)` and dynamically emits a strict `CorsPolicy` echoing that **single** origin with `AllowCredentials()`, explicit headers, and `Access-Control-Allow-Methods` (never wildcard `*`, never `AllowAnyOrigin()`).
3. **Dynamic CSRF Origin Enforcement (`CsrfMiddleware`):**
   - Replace startup-only `CsrfOptions.TrustedOrigins` copy (`CsrfMiddleware.cs:563–580`) with `await _originEvaluator.IsTrustedOriginAsync(requestOrigin, context.RequestAborted)` while retaining static config origins for non-DI fallback tests.

---

## 5. Solution for `GAP-03`: Custom-Domain First-Party Session Micro-Relay & SCRIPE-as-IdP Decoupling

### 5.1 Minimal First-Party Custom-Domain Session Micro-Relay (No 3rd-Party Cookies, No Broad BFF Bloat)
- **Why micro-relay beats both 3rd-party cookies and a full BFF:**
  - Setting `scripe_refresh_token` on `api.scripe.org` with `SameSite=None` fails silently when `https://portal.club.com` reloads and calls `api.scripe.org/api/v1/auth/admin/refresh` under Safari ITP / third-party cookie blocking.
  - Conversely, proxying all platform REST endpoints through Next.js would add latency, double bandwidth/cold-starts, and complicate file uploads/streaming.
  - **Architecture:** When `window.location.hostname` is an external verified custom domain (not `scripe.org` / `.scripe.org` / `localhost`), `SCRIPE-Frontend` delegates **ONLY cookie-bearing refresh operations** to 3 thin Next.js App Router handlers (`SCRIPE-Frontend/src/app/api/auth/session/`):
    1. `POST /api/auth/session/establish`: Accepts `{ code, state }` (or in future `{ email, ... }` when Decision 2 native custom-domain login enables), validates request `Host`/`Origin` matches same-origin custom domain, calls `POST https://api.scripe.org/api/v1/auth/sso/handoff` forwarding client metadata (`X-Forwarded-For`, `User-Agent`, `Origin`) + authenticated relay header (`X-Scripe-Session-Relay` HMAC using shared server secret, or `CookieAuthMiddleware` relay mode), extracts the issued `scripe_refresh_token` from backend response, and writes **`__Host-scripe_refresh_token`** (`HttpOnly; Secure; SameSite=Lax; Path=/`) directly on `portal.club.com`. Strips any refresh secret from browser JSON and returns `{ accessToken, expiresAt, type, ... }`.
    2. `POST /api/auth/session/refresh`: Reads incoming first-party `__Host-scripe_refresh_token` cookie on `portal.club.com`, relays server-to-server to `POST https://api.scripe.org/api/v1/auth/admin/refresh` (with `Origin: https://portal.club.com`), rotates `__Host-scripe_refresh_token` on `portal.club.com` (clearing it on 401/revocation), and returns `{ accessToken, expiresAt }` to `SecureTokenService` in memory.
    3. `POST /api/auth/session/logout`: Forwards revocation to `POST https://api.scripe.org/api/v1/auth/admin/logout` (with `"logoutScope": "app"` default) and expires `__Host-scripe_refresh_token` on `portal.club.com`.
  - **All bearer-authenticated API traffic** (`api.service.ts` attaching `Authorization: Bearer <in-memory JWT>`) continues calling `https://api.scripe.org` **directly** from the browser via dynamic CORS (`GAP-02` fix), with `credentials: "omit"` on custom domains for non-auth routes so zero third-party cookies are ever relied upon!

### 5.2 SCRIPE-as-IdP Decoupling (`OidcLoginController` / `OidcServerController` / `SamlServerController`)
- Add distinct `Tenancy:AuthBaseUrl` (Prod: `https://auth.scripe.org`) and configure `OpenIddict:FrontendBaseUrl = "https://auth.scripe.org"` independently of `Tenancy:FrontendBaseUrl` (`https://admin.scripe.org`).
- Update `OidcLoginController.cs:68–73` and `OidcServerController.cs:196–200` to resolve interactive login (`/login`) and consent (`/authorize`) URLs from `OpenIddict:FrontendBaseUrl` -> `Tenancy:AuthBaseUrl` fallback `Tenancy:FrontendBaseUrl` when `DecoupleIdpInteractiveFrontendUrl` is active.
- Add `https://auth.scripe.org` to `Cors:AllowedOrigins` & `WebAuthn:AllowedOrigins` readiness lists.
- **Unchanged Contracts:** OpenIddict issuer URI, `/.well-known/openid-configuration`, `/.well-known/jwks`, `/connect/authorize`, `/connect/token`, `/api/v1/auth/saml/sso`, `/api/v1/auth/saml/metadata`, and `OAuthApplication` schemas remain 100% intact.

---

## 6. Decision 2: WebAuthn Passkey Compatibility & Zero-Breakage Migration Plan

### 6.1 The Immutable WebAuthn Constraint
- In WebAuthn (W3C Level 2/3 §5.4.3), a credential's `rpId` is cryptographically hashed inside authenticator-signed `authenticatorData.rpIdHash` at registration time and **cannot be changed afterwards**.
- Today (`IDENTITY_AS_BUILT_AUDIT.md §4.1`):
  - Production `WebAuthn:RpId = "admin.scripe.org"` (`appsettings.Production.json:469–484`).
  - `auth.scripe.org` is a **sibling** subdomain of `scripe.org`, NOT a child of `admin.scripe.org`. A browser on `https://auth.scripe.org` **cannot** create or assert `rpId = "admin.scripe.org"`.
  - Custom domains (`portal.club.com`) have a different eTLD+1 and cannot assert `"admin.scripe.org"` or `"scripe.org"` directly.
  - `"scripe.org"` IS a valid registrable parent RP ID for **both** `auth.scripe.org`, `admin.scripe.org`, and `*.admin.scripe.org`.
  - `AdminPasskey` (`AdminPasskey.cs`, `AdminPasskeyConfiguration.cs`) does **not** currently store which `RpId` created the credential.

### 6.2 Three-Step Zero-Breakage Passkey Migration Plan

| Rollout Step | Origin Handling & Config | Schema / Service Behavior | Existing `"admin.scripe.org"` Passkeys |
|---|---|---|---|
| **Initial Central Federation (`Decision 2` Baseline)** | Native password & passkey login stay on `admin.scripe.org` and `*.admin.scripe.org`. Custom domains keep SSO/OTP/password (`auth.scripe.org` hosts Enterprise SSO + IdP consent UI). | Add `AdminPasskey.RpId` (`nvarchar(253)`, **backfilled to `'admin.scripe.org'`** across SQL Server/Oracle/PostgreSQL), `AdminPasskey.RegistrationOrigin` (`255`), and `WebAuthnChallenge.RpId` (`253`). Stamp `RpId` on every new registration. | **100% untouched & functional** on `admin.scripe.org` and `*.admin.scripe.org`. |
| **Shared-Parent `"scripe.org"` Registration & Dual-RP Assertion** | Update `WebAuthn:RpId = "scripe.org"` for **new** registrations; set `AllowedRpIds = ["scripe.org", "admin.scripe.org"]`; keep `"admin.scripe.org"` in `AllowedOrigins` plus `"https://auth.scripe.org"`. | `CompletePasskeyRegistrationCommandHandler` records the ceremony `RpId` (`"scripe.org"`). `BeginPasskeyAuthenticationHandler` / `BeginSudoPasskeyCommandHandler` inspects the origin & admin's stored `AdminPasskey.RpId` rows: on `admin.scripe.org`, serve `"scripe.org"` keys if present or `"admin.scripe.org"` for legacy keys (plus dual-RP assertion UI fallback); `VerifyAssertionWithOptionsAsync` validates against persisted `WebAuthnChallenge.RpId`. | Existing `"admin.scripe.org"` keys continue working on `admin.scripe.org` / `*.admin.scripe.org`; newly enrolled keys work on BOTH `admin.scripe.org` AND `auth.scripe.org`! |
| **Future Central Native & Passkey Migration (Opt-In Flag)** | Enable central native password + passkey sign-in on `https://auth.scripe.org` (redirecting custom domains like `portal.club.com` -> `https://auth.scripe.org` via handoff ticket so passkeys work everywhere under `rpId = "scripe.org"`!). | On `auth.scripe.org`, filter `allowCredentials` to `p.RpId == "scripe.org"`. If an identified admin owns only legacy `"admin.scripe.org"` passkeys, `auth.scripe.org` informs them gracefully to sign in with password/SSO/OTP (or complete a one-time `"admin.scripe.org"` legacy passkey bridge) and prompts optional silent/guided re-registration under `"scripe.org"` in `/account/security` without deleting legacy keys. | Legacy keys are **never invalidated**; admins migrate smoothly on next passwordless enrollment or device touch. |

---

## 7. Solution for `GAP-05`: Split Logout Semantics & Multi-Tab / Multi-Principal Isolation

### 7.1 Explicit Logout Separation: App-Local vs. Central SSO Logout

| Scenario | Trigger | Cookies & Tokens Cleared | Preserved State | Redirect Target |
|---|---|---|---|---|
| **App-Local Logout (`logoutScope: "app"`, default)** | User clicks Sign Out inside `https://portal.club.com` or `https://ahly.admin.scripe.org` | Revokes active `RefreshToken` family for that app session; expires `__Host-scripe_refresh_token` (custom domain) or `scripe_refresh_token` (same-site) + `scripe_sudo_token`; clears in-memory JWT & origin `app-storage` auth slice | **`scr.oidc.session`** (central SSO cookie on `api.scripe.org` / `auth.scripe.org`) stays intact unless `"central"` scope is requested; other tenants/custom domains unaffected | Originating tenant `/login` (with optional `?logged_out=1`, **not** silently re-triggering IdP auto-SSO loop!) |
| **Central SSO Logout (`logoutScope: "central"`, or `GET /oidc/logout`)** | User chooses *"Sign out everywhere"* on `auth.scripe.org` OR RP triggers OIDC `end_session` | Revokes central SSO refresh session + signs out `OidcSession` (`scr.oidc.session`) + clears `scripe_refresh_token` & `scripe_sudo_token` | External IdP session remains unless tenant IdP opts into front-channel/back-channel SLO later | Verified `post_logout_redirect_uri` (OpenIddict) or `https://auth.scripe.org/login?logged_out=1` |

- **Backend Change (`AdminAuthController.Logout`, `UserAuthController.Logout`):** Update `AuthCookiePolicy.ClearSessionCookies` with `bool clearOidcSession` (`false` for app-local logout, `true` only when `logoutScope == "central"` or `/oidc/logout`).
- **Frontend Change (`useAuthLogout.ts`):**
  1. Call `authBroadcast.broadcastLogout({ origin: window.location.origin, tenantCode, principalId })` immediately on logout.
  2. On custom domains, invoke `POST /api/auth/session/logout` so the first-party `__Host-scripe_refresh_token` cookie is cleared synchronously.
  3. Resolve post-logout route cleanly (subdomains stay on `{origin}/login`, path-based uses `/login?_tenant=...`, central SSO mode navigates to `https://auth.scripe.org/login?logged_out=1` without `redirect=` re-auth bounce).

### 7.2 Multi-Tab & Multi-Principal State Separation
1. **Cross-Tab Sync & Principal Guard (`broadcast-auth.ts`, `useAppStore.ts`, `route-guard.tsx`):**
   - Attach `{ origin, tenantId, tenantCode, principalId, principalType }` metadata to `authBroadcast` login/logout/refresh events.
   - Ignore cross-origin / foreign-tenant broadcasts and surface an explicit session-changed prompt (or clean reload) when Tab B switches `principalId` on the same origin (`!samePrincipal`), preventing silent permission/UI cross-contamination.
   - Broadcast `LOGIN_SUCCESS` from `useSsoCallbackHandler.ts` after `sso/handoff` establishes tokens so concurrent tabs on the same origin recover immediately.
2. **Per-Origin Tab Verification & Removal of `sessionStorage` SSO Secrets:**
   - Track an in-memory / `sessionStorage` per-tab **`activePrincipalKey` (`{principalType}:{tenantId}:{principalId}`)** verified on focus/visibility/route-guard hydration against `useAppStore.user?.id`: if another tab overwrote `localStorage["app-storage"]` with a *different* admin/user, Tab A re-synchronizes cleanly instead of rendering mixed stale sidebar permissions with new tokens.
   - Remove all `sso_code_verifier`, `sso_state`, `sso_provider_id`, `sso_linking`, and `sso_linking_origin` keys from `sessionStorage` under central federation (`SsoRepository.ts`, `useExternalLoginsViewModel.ts`), eliminating concurrent-tab PKCE clobbering.

---

## 8. Feature Flags, Dual-Mode Multi-DB Plan & Rollback Matrix

### 8.1 Feature-Flag Activation Sequence (All Independent, Zero-Downtime)

| Feature Flag (`Authentication:CentralFederation:*`) | Default Initial | Purpose & Safe Rollback |
|---|---|---|
| `Enabled` | `false` -> `true` (dev/staging first) | Master switch enabling canonical `https://auth.scripe.org` federation discovery/routing |
| `EnableCentralOidcGetCallback` | `false` -> `true` | Activates `GET /api/v1/auth/oidc/callback` + central `CallbackUrlCard` copy; keeps `POST /api/v1/auth/oidc/callback` active during migration window |
| `EnableUnifiedHandoffTicket` | `false` -> `true` | Routes OIDC & SAML through SHA-256 atomic `ExternalAuthHandoffTicket` (`POST /api/v1/auth/sso/handoff`); rollback restores `CompleteSamlLoginCommand` path |
| `EnableDynamicVerifiedDomainCorsAndCsrf` | `false` -> `true` | Switches `DynamicVerifiedCorsPolicyProvider` + `CsrfMiddleware` to cached `ITenantDomainRepository`; rollback falls back to static `Cors:AllowedOrigins` |
| `EnableCustomDomainFirstPartySessionRelay` | `false` -> `true` | Activates `/api/auth/session/*` micro-relay on verified custom domains; `*.scripe.org` remains direct |
| `DecoupleIdpInteractiveFrontendUrl` | `false` -> `true` | Points `OidcLoginController` / `OidcServerController` login & `/authorize` consent to `https://auth.scripe.org` |
| `EnableCentralNativeAndPasskeyMigration` | **`false`** (`Decision 2`) | Locked `false` in initial release; enables `auth.scripe.org` native password/passkey login only after the `"scripe.org"` RP ID dual-mode upgrade |

### 8.2 Multi-DB Schema Impact (SQL Server, Oracle, PostgreSQL)
- **External Federation Centralization & Unified Handoff (Initial Release):** **Zero EF migrations required** (`ExternalAuthStateTicket` and `ExternalAuthHandoffTicket` live in distributed cache `ICacheService`; `IdentityProvider`, `ExternalLogin`, `OAuthApplication`, `TenantDomain`, and OpenIddict tables require zero schema edits).
- **WebAuthn RP ID Migration (`AdminPasskey.RpId`):** Additive EF Core migration generated concurrently across **SQL Server**, **Oracle** (`VARCHAR2(253)`), and **PostgreSQL** (`varchar(253)`), adding nullable `RpId` (`MaxLength(253)`, default-backfilled to `'admin.scripe.org'` for existing rows) and `RegistrationOrigin` (`MaxLength(255)`) on `AdminPasskey`, plus `RpId` (`MaxLength(253)`) on `WebAuthnChallenge`. Safe for zero-downtime rolling deploy & backward rollback.

---

## 9. Implementation & Verification Matrix (Stage 3–4 Handoff Targets)

1. **Protocol & Security Tests (`SCRIPE-Backend`):**
   - `GET /api/v1/auth/oidc/callback`: PKCE validation from server cache only, `state` tampering rejected, open-redirect `returnOrigin`/`returnPath` rejected, IdP `error=` safely sanitized.
   - `POST /api/v1/auth/sso/handoff`: Concurrent replay (`Task.WhenAll`) redeems **at most once** via SHA-256 `TryAddAsync` claim; mismatched `State` invalidates ticket immediately; `Purpose == "link"` ignores any attempt to mint session tokens and binds strictly to `ExpectedLinkAdminId`.
   - SAML global provider (`TenantId == null`): matches tenant admins via `FindByEmailAcrossTenantsAsync` and triggers workspace picker cleanly.
   - Dynamic CORS & CSRF: Unverified, deleted, or suspended `TenantDomain` fails closed (`403`); verified active `TenantDomain` permits CORS preflight + CSRF mutation; domain revocation clears `auth:trusted-origin:{host}` cache immediately.
   - Split Logout: `logoutScope = "app"` clears `scripe_refresh_token` while preserving `scr.oidc.session`; `logoutScope = "central"` clears both.
   - WebAuthn RP ID: `"admin.scripe.org"` assertions still pass on `admin.scripe.org`; `"scripe.org"` assertions pass on both `auth.scripe.org` and `admin.scripe.org`; cross-RP mismatches (`"admin.scripe.org"` key asserted from `auth.scripe.org` or `"club.com"`) fail closed.
2. **E2E & Custom-Domain Tests (`SCRIPE-Frontend` + Playwright):**
   - Unmocked custom-domain session establish/refresh/logout via `/api/auth/session/*` with **zero `api.scripe.org` third-party cookies**, surviving hard browser reload without login redirect loop.
   - Cross-tab logout propagation (`broadcastLogout`) and multi-tab SSO callback isolation.
