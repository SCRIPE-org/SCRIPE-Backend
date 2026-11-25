# SCRIPE Central Identity & Federation — As-Built Architecture Audit

**Document Status:** Verified Read-Only Code & Config Audit (Stage 2)  
**Branch:** `feat/central-identity-federation` (Baseline: `SCRIPE-Backend` `366549467` / `SCRIPE-Frontend` `4a81c5a7f`)  
**Owner:** `fed-architect` (Identity & Federation Architect)  
**Truth Classification Legend (per `SCRIPE_Ultimate_Master_Blueprint.md`):**
- `IMPLEMENTED_VERIFIED`: Code, wiring, and tests directly verified in current source files.
- `IMPLEMENTED_PARTIAL`: Real production code exists and handles core paths, but exhibits verified architectural gaps (`GAP-01`..`GAP-05`) or missing edge-case coverage across multi-domain / centralized federation flows.
- `DECIDED`: Target design decision approved by Founder (to be specified in [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md)).

---

## Executive Summary & Truth Matrix

SCRIPE already possesses a substantive, security-hardened authentication and federation stack inside the **`Identity` module** (`SCRIPE-Backend/src/Modules/Identity`) and **`SCRIPE-Frontend/src/modules/shared/auth`**, strictly separated from machine-to-machine connectors in the **`Integrations` module**. Both **External Inbound Federation** (OIDC, OAuth2/PKCE, SAML 2.0 SP, plus legacy User-only social login) and **SCRIPE-as-IdP** (OpenIddict Server + SAML 2.0 IdP) are implemented in code — surpassing stale notes in `docs-export/both/en/book.md:39856` and `IdentityProvider.cs:29` that still describe SAML 2.0 as planned.

However, authentication currently executes **per frontend origin** (`admin.scripe.org`, `{code}.admin.scripe.org`, or customer custom domains `club.com`) rather than through a canonical central identity origin (`https://auth.scripe.org`), creating **five verified structural gaps (`GAP-01`..`GAP-05`)**:
1. **`GAP-01`**: OIDC/OAuth2 lacks a central backend `GET /api/v1/auth/oidc/callback` endpoint; the SPA defaults `redirect_uri` to `${window.location.origin}/sso/callback` and keeps PKCE/linking state in origin-bound `sessionStorage`.
2. **`GAP-02`**: Production CORS (`CorsConfiguration.cs`) and CSRF (`CsrfMiddleware.cs`) load static `Cors:AllowedOrigins` at startup and never query verified custom domains from `ITenantDomainRepository`.
3. **`GAP-03`**: Cross-site custom domains depend on a third-party `SameSite=None` refresh cookie on `api.scripe.org`, while SCRIPE-as-IdP interactive redirects (`OidcLoginController`, `OidcServerController`) hardcode `Tenancy:FrontendBaseUrl` (`https://admin.scripe.org`).
4. **`GAP-04`**: SAML ACS (`saml-login-code:{code}`) and workspace selection (`sso-login-selection:{tempToken}`) use unhashed cache keys, SAML redemption (`CompleteSamlLoginCommandHandler`) performs non-atomic `GetAsync` + `RemoveAsync`, and `ExternalAuthStateTicket` omits `ReturnPath`, `TargetTenantId`, `StaySignedIn`, and `ExpectedPrincipalId`.
5. **`GAP-05`**: Logout is not split between app-local logout vs. central SSO logout (`OidcSession`), `useAppStore` persists a single global `app-storage` slot per origin, `useAuthLogout` omits cross-tab broadcast, and existing WebAuthn passkeys are bound to `rpId = "admin.scripe.org"` without stored `RpId` metadata (`AdminPasskey`).

| Capability Area | Primary Code Owners | Blueprint Truth Status | Primary Gap / Note |
|---|---|---|---|
| `Identity` vs `Integrations` Boundary | `Identity` module vs `IntegrationsController.cs` | `IMPLEMENTED_VERIFIED` | Clean module isolation confirmed |
| Built-in Global Social Login (`User`-only) | `ExternalLoginCommandHandler.cs`, `ExternalAuthService*.cs` | `IMPLEMENTED_PARTIAL` | `User`-only; non-PKCE; zero local sandbox creds |
| Enterprise OIDC / OAuth2 Client (SP) | `OidcClientController.cs`, `OidcClientService*.cs`, `ExternalAuthStateStore.cs` | `IMPLEMENTED_PARTIAL` | `GAP-01`, `GAP-04` (no `GET callback`, `sessionStorage` PKCE) |
| Enterprise SAML 2.0 Client (SP) | `SamlClientController*.cs`, `SamlClientService*.cs`, `CompleteSamlLoginCommandHandler.cs` | `IMPLEMENTED_PARTIAL` | `GAP-04` (non-atomic code redeem, global email scope, no workspace picker) |
| Tenant & Platform IdP Governance + SSRF Guard | `PlatformTenantIdentityProvidersController.cs`, `IdentityProvidersController.cs`, `TestIdentityProviderConnectionCommandHandler.cs` | `IMPLEMENTED_VERIFIED` | `inherit` vs `custom` mode + edition/feature gates verified |
| SCRIPE-as-IdP: OpenIddict OIDC Server | `DependencyInjection.Authentication.cs`, `OidcServerController*.cs`, `OidcLoginController.cs` | `IMPLEMENTED_PARTIAL` | `GAP-03` (`FrontendBaseUrl` coupled to `admin.scripe.org`) |
| SCRIPE-as-IdP: SAML 2.0 IdP Server | `SamlServerController*.cs`, `SamlServerService*.cs` | `IMPLEMENTED_PARTIAL` | `GAP-03`, `GAP-04` (uses `OidcLoginController` + non-atomic `saml-sso-resume`) |
| `OAuthApplication` Dual Persistence & Quotas | `OAuthApplicationsController.cs`, `CreateOAuthApplicationCommandHandler.cs`, `TenantQuotaService.cs` | `IMPLEMENTED_VERIFIED` | Dual OpenIddict + `OAuthApplication` storage + tier quotas |
| Native Auth (Password, 2FA, MagicLink, OTP, QR, Sudo) | `AdminAuthController.cs`, `UserAuthController.cs`, `MagicLinkController.cs`, `PhoneOtpLoginController.cs`, `QrLoginController.cs`, `SudoController.cs` | `IMPLEMENTED_VERIFIED` | Unified via `SessionIssuerService` & `ISecurityPolicyService` |
| WebAuthn / FIDO2 Passkeys | `PasskeyController.cs`, `Fido2PasskeyService*.cs`, `AdminPasskey.cs` | `IMPLEMENTED_PARTIAL` | `GAP-05` (`RpId = "admin.scripe.org"` only; no `RpId` column on `AdminPasskey`) |
| Cookies, CORS, CSRF, Proxy & Custom Domains | `AuthCookiePolicy.cs`, `CookieAuthMiddleware.cs`, `CorsConfiguration.cs`, `CsrfMiddleware.cs`, `ExternalRedirectUriValidator.cs` | `IMPLEMENTED_PARTIAL` | `GAP-02`, `GAP-03`, `GAP-05` |

---

## 1. Module Boundaries: `Identity` vs. `Integrations` (Blueprint Reconciliation)

Per `SCRIPE_Ultimate_Master_Blueprint.md` (Module Ownership & Identity sections):
- **`Identity` Module (Core Platform):** Owns human principals (`Admin`, `User`), authentication flows, sessions, refresh tokens, `Tenant`, `TenantDomain`, `IdentityProvider`, `ExternalLogin`, `OAuthApplication`, `AdminPasskey`, `WebAuthnChallenge`, `QrLoginSession`, RBAC/PBAC, and SCRIPE-as-IdP endpoints (`IMPLEMENTED_VERIFIED`).
- **`Integrations` Module (Horizontal Foundation):** Controlled via `SCRIPE-Backend/src/Host/API/Controllers/Integrations/IntegrationsController.cs` (L1–400 verified). Owns strictly machine-to-machine connectivity: `Integration` catalog records, outbound tenant `ApiKey` lifecycle, `Webhook` subscriptions, delivery engines, and external adapter sync jobs (`IMPLEMENTED_VERIFIED`).
- **Personal Account Separation:** `SCRIPE-Backend/src/Host/API/Controllers/Identity/AccountController.Integrations.cs` (L1–68) exposes personal connected SSO visibility (`GetAccountIntegrationsQuery`) and Personal Access Tokens (`pats/{patId}`), keeping user/admin identity linking completely separate from `IntegrationsController`. Zero SSO, OpenIddict, or SAML protocol logic lives in `Integrations`.

---

## 2. External Inbound Federation Inventory (SP Mode)

### 2.1 Built-in Global Social Login (`User`-Only) — `IMPLEMENTED_PARTIAL`
- **Endpoints & Handlers:** `UserAuthController.cs` (`POST /api/v1/auth/user/login/{provider}`) dispatches `ExternalLoginCommandHandler.cs` (`L1–189`) and `ExternalAuthService.cs` (`L1–291`) / `.Microsoft.cs` (`L1–191`) / `.Apple.cs` (JWKS + OIDC discovery). Supports `google`, `facebook`, `apple`, `microsoft` via `ExternalAuthSettings.cs` (`L1–32`).
- **Security Constraints:** Explicitly rejects `AdminId` matches (`ExternalLoginCommandHandler.cs`), rejects unverified emails, and rejects ambiguous multi-tenant duplicate user email matches (`matchingUsers.Count > 1` at `ExternalLoginCommandHandler.cs:127`). Does **not** support Admins or PKCE/custom OIDC tenant configs (`OidcClientController` handles those).

### 2.2 Configurable Enterprise OIDC & OAuth2 Client (`IdentityProvider`) — `IMPLEMENTED_PARTIAL`
- **Controllers & DTOs:** `OidcClientController.cs` (`L1–253`) under `api/v{version:apiVersion}/auth/oidc`:
  - `GET providers/admin` & `GET providers/user`
  - `POST challenge` (`OidcChallengeRequest.cs:1–6`) -> `InitiateOidcChallengeCommandHandler.cs:1–68` -> returns `OidcChallengeResultDto` (`AuthorizationUrl`, `CodeVerifier`, `State` at `OidcChallengeResultDto.cs:6–10`).
  - `POST callback` (`OidcCallbackRequest.cs:1–13`) -> `ProcessOidcCallbackCommandHandler.cs:1–196`, `.TokenIssuance.cs:1–228`, `.WorkspaceAndLinking.cs:1–290`, `.WorkspaceAndLink.cs:1–160`.
  - `POST complete-workspace-selection` -> `CompleteOidcWorkspaceSelectionCommandHandler.cs:1–158`.
  - **Absent Endpoint:** **No `[HttpGet("callback")]` action exists** on `OidcClientController` (`OidcClientController.cs:125` only accepts `POST`).
- **Protocol & Security Controls (`OidcClientService*.cs`):**
  - Supports OIDC (discovery + JWKS signature validation + `nonce` claim match + Microsoft Entra `{tenantid}` templated issuer validation) and pure OAuth2 (e.g., GitHub verified primary `/user/emails`).
  - Uses PKCE S256 (`OidcClientService.cs`), SSRF validation (`IdpConnectionProbe`), strict redirect validation (`ExternalRedirectUriValidator.cs:1–134`), `ClaimBag` attribute mapping, `TrustIdpMfa` `amr`/`acr` inspection (`ProcessOidcCallbackCommandHandler` + `ExternalAdminSessionService.cs:1–251`).
  - Server-side state (`ExternalAuthStateStore.cs:1–67`): SHA-256 hashed cache keys (`auth:ext-state:{hash}`, `auth:ext-state-used:{hash}`), 10-minute TTL, atomic `TryAddAsync` consumption (`ExternalAuthStateTicket.cs:1–43`).
  - Account linking (`ExternalAuthPurposes.Link` at `ExternalAuthPurposes.cs:6–20`): Initiated behind Sudo elevation via `AdminAuthController.ExternalAndReset.cs` -> `InitiateAdminExternalLoginLinkCommandHandler.cs:1–127`, binding `LinkAdminId` and `LinkTenantId` inside the server-side `ExternalAuthStateTicket` (never trusting callback claims to overwrite `AdminId`). Legacy direct-link endpoints return `410 Gone`.
  - Verified-email auto-linking + subject-swap protection (`ProcessOidcCallbackCommandHandler.WorkspaceAndLinking.cs:182–255`), cross-tenant workspace picker (`sso-login-selection:{tempToken}` with 15-minute TTL and `sso-login-selection-used:{token}` `TryAddAsync` replay guard at `CompleteOidcWorkspaceSelectionCommandHandler.cs:114–120`).

### 2.3 Configurable SAML 2.0 Client (SP) — `IMPLEMENTED_PARTIAL`
- **Controllers & Services:** `SamlClientController.cs` (`L1–240`) & `.Helpers.cs` (`L1–118`) under `api/v{version:apiVersion}/auth/saml`:
  - `GET login` (302 AuthnRequest to IdP; captures `ReturnOrigin` on `ExternalAuthStateTicket`).
  - `POST acs/{providerId}` (exempted from CSRF via `CsrfMiddleware.cs:97` `"api/v1/auth/saml/acs/"`; validates XML signature against pinned IdP X.509 cert via `SamlClientService.cs:1–295` & `.Config.cs:1–191`, checks `InResponseTo == ticket.Nonce`, `AllowedAudienceUris`, `SamlIdpEntityId`; validates `ReturnOrigin` via `ExternalRedirectUriValidator.ResolveFrontendOriginAsync`).
  - `POST callback` -> `CompleteSamlLoginCommandHandler.cs:1–77` (exchanges `Code` + `State` via `SamlPendingLoginData.cs:11–51`).
- **SAML Handler & Ticket Asymmetries (`GAP-04`):**
  - `SamlClientController.cs:170–194` caches unhashed `saml-login-code:{code}` (2m TTL) and redirects 302 to `{origin}/sso/saml/callback?code=...&state=...` (or `?linked=1`).
  - `CompleteSamlLoginCommandHandler.cs:46–60` executes `GetAsync` followed by unconditional `RemoveAsync` (lacking atomic `TryAddAsync` consumed marker).
  - `AuthenticateExternalSamlUserCommandHandler.cs:125` calls `_adminRepository.GetByEmailAsync(email, provider.TenantId, ct)`, where `AdminRepository.cs:96–98` filters `a => a.TenantId == null` when `provider.TenantId` is `null` — meaning global SAML providers (`TenantId == null`) cannot discover tenant admins via `FindByEmailAcrossTenantsAsync` and have no multi-workspace picker equivalent to OIDC (`OidcWorkspaceDto`).

### 2.4 Provider Governance, Scope, Visibility & Quotas — `IMPLEMENTED_VERIFIED`
- **Controllers:**
  - Platform Super-Admin tenant IdP management: `PlatformTenantIdentityProvidersController.cs` (`L1–254`).
  - Tenant self-service IdP management & connection probe: `IdentityProvidersController.cs` (`L1–212`), `CreateIdentityProviderCommandHandler.cs` (`L1–152`) & Validator (`L1–89`), `TestIdentityProviderConnectionCommandHandler.cs` (`L1–195`), `IdentityProviderRepository.cs` (`L1–193`).
- **Scoping & Visibility (`IdentityProviderScope.cs:1–55`, `GetEnabledIdentityProvidersQueryHandler.cs:1–114`):** Supports global (`TenantId == null`) and tenant-scoped (`TenantId == {guid}`) providers, tenant SSO mode (`inherit` vs `custom`), `EnabledForAdmins`/`EnabledForUsers` visibility, feature/edition gating (`IdentityFeatureProvider.*`), and uniqueness constraint `IX_IdentityProviders_Slug_TenantId` (`IdentityDbContext.Indexes.cs:87`).
- **Persistence:** Configured in `IdentityDbContext.cs:90–118` and `IdentityDbContext.Indexes.cs:77–91` (`ExternalLogin` cascade-deletes on `Admin`/`User`, `SetNull` on `IdentityProvider`).

### 2.5 Frontend Inbound SSO & Linking UX — `IMPLEMENTED_PARTIAL`
- `SsoRepository.ts:29–63` sets `redirectUri = ${window.location.origin}/sso/callback`, stores `sso_code_verifier`, `sso_state`, `sso_provider_id` in `sessionStorage` (`L53–55`), and derives linking mode from `sessionStorage["sso_linking"]` (`L63`).
- `CallbackUrlCard.tsx:54` & `TenantIdentityProviderDialog.tsx:99` display `${window.location.origin}/sso/callback` as the copyable callback URI for operators.
- `useSsoProviders.ts:1–123` & `SsoProviderButtons.tsx:1–175` fetch enabled IdPs per current tenant origin.
- `useSsoCallbackHandler.ts:1–289` & `ssoCallbackHandlers.ts:1–296` drive `/sso/callback` and `/sso/saml/callback`, plus `useExternalLoginsViewModel.ts:60–81` & `ConnectedEnterpriseSsoCard.tsx:1–231` handle `/account/security` linking.

---

## 3. SCRIPE-as-IdP Inventory (OIDC Server + SAML 2.0 IdP)

### 3.1 OpenIddict OIDC Server — `IMPLEMENTED_PARTIAL`
- **Configuration (`DependencyInjection.Authentication.cs:77–158`):** Registers OpenIddict Core/Server/Validation with EF Core stores in `IdentityDbContext` (Oracle `NCLOB` overrides at `IdentityDbContext.cs:130–150`). Endpoints configured: `.SetAuthorizationEndpointUris("/connect/authorize")`, `.SetTokenEndpointUris("/connect/token")` (`L85–86`), plus OpenIddict default `/.well-known/openid-configuration` & `/.well-known/jwks` discovery/JWKS (exempted from CSRF via `CsrfMiddleware.cs:100` `"/.well-known/"`, and `/connect/` excluded from CSRF/InputSanitization/ReplayProtection at `CsrfMiddleware.cs:101`). Issuer resolves dynamically from the incoming HTTPS API authority (`https://api.scripe.org` via `ForwardedHeadersConfiguration`).
- **Interactive Login & Consent Bridge (`OidcLoginController.cs:1–157`, `OidcServerController*.cs`):**
  - `GET/POST /connect/authorize` (`OidcServerController.cs:70–264`) validates request, checks `IsOidcSessionActiveAsync` (against `OidcSession` cookie + live `{CookiePrefix}_refresh_token` in DB), redirects unauthenticated callers to `/oidc/login?returnUrl=...`, and redirects consent prompts to `{frontendUrl}/authorize?...&consent_ticket=...` (`src/app/(auth)/authorize/page.tsx`).
  - `OidcLoginController.cs:68–73` and `OidcServerController.cs:196–200` resolve `{frontendUrl}` from `ITenantUrlResolver.GetPlatformUrl("")` / `OpenIddict:FrontendBaseUrl`, currently bound to `Tenancy:FrontendBaseUrl` (`https://admin.scripe.org` in `appsettings.Production.json`).
  - `GET ~/oidc/logout` (`OidcLoginController.cs:146–156`) calls `HttpContext.SignOutAsync("OidcSession")` only.

### 3.2 SAML 2.0 IdP Server — `IMPLEMENTED_PARTIAL`
- **Controllers & Services:** `SamlServerController.cs` (`L1–230`), `.Helpers.cs` (`L1–95`), `SamlServerService.cs` (`L1–264`), `.Config.cs` (`L1–135`).
  - Exposes `GET/POST /api/v1/auth/saml/sso` and `GET /api/v1/auth/saml/metadata`.
  - Uses `Security:SigningCertificatePfxBase64` (`SecurityCertificateLoader.cs:17`, mandatory outside Development).
  - Bridges authentication through `/oidc/login` + `OidcSession` cookie + cache key `saml-sso-resume:{handle}` (non-atomic `GetAsync` + `RemoveAsync`) and reads `application.AccessTokenLifetimeMinutes` (`SamlServerService.cs:200–201`).

### 3.3 `OAuthApplication` & Edition Quotas — `IMPLEMENTED_VERIFIED`
- `OAuthApplicationsController.cs` (`L1–188`), `CreateOAuthApplicationCommandHandler.cs` (`L1–262`), `TenantQuotaService.cs` (`L1–146`).
- Synchronizes SCRIPE `OAuthApplication` rows (`IdentityDbContext.cs:120–127`, unique `ClientId` index at `IdentityDbContext.Indexes.cs:95`) with OpenIddict `IOpenIddictApplicationManager`, enforcing edition quotas on connected apps and strict `redirect_uri` / grant-type allowlists.

---

## 4. Native Auth, Session, Cookie, CORS, CSRF & Proxy Security Pipeline

### 4.1 Native Admin & User Authentication Channels — `IMPLEMENTED_VERIFIED` (Passkey RP ID `IMPLEMENTED_PARTIAL`)
- **Password + Lockout + Workspace Discovery:** `AdminAuthController.cs` (`L1–232`, `login`, `refresh`, `discover-workspaces`, `logout`, `principal`, `sessions`, `password-reset`) and `UserAuthController.cs` (`L1–256`) backed by `$s2$` PBKDF2/Salted hashing, `AdminLoginCommandHandler*.cs`, and `DiscoverWorkspacesQueryHandler.cs`.
- **MFA & Security Policy Engine:** Unified under `SessionIssuerService.cs` (`L1–70`), `ISecurityPolicyService`, and `ExternalAdminSessionService.cs` (`L1–251`): enforces account lockout, tenant suspension, hybrid MFA (`Requires2FA` + `TwoFactorPendingToken`), `mustChangePassword` (`mcp`), `requireMfaEnrollment` (`mfa_enroll`), and `Jwt:ExpiryMinutes = 30` (`appsettings.json:491`, `appsettings.Production.json:387` — note `book.md:4496` erroneously states `15 minutes`), overridden by tenant/edition policy.
- **Passwordless & Elevated Channels:**
  - **Magic Link:** `MagicLinkController.cs` (`POST /api/v1/auth/magic-link/request`, `POST verify`) -> `RequestMagicLinkLoginCommandHandler` / `VerifyMagicLinkLoginCommandHandler` (`AdminRepository.DiscoveryQueries.cs:195–212` atomic `TryConsumeMagicLinkTokenAsync`, 10m TTL).
  - **Phone OTP:** `PhoneOtpLoginController.cs` (`POST /api/v1/auth/phone-otp/request`, `POST verify`).
  - **QR Cross-Device:** `QrLoginController.cs` (`POST /api/v1/auth/qr-login/session`, `GET session/{id}/status`, `POST approve`, `POST reject`).
  - **Sudo Elevation:** `SudoController.cs` (`scripe_sudo_token`, password / TOTP / biometric WebAuthn via `BeginSudoPasskeyCommandHandler` & `BiometricSudoVerifyCommandHandler`).
  - **Onboarding:** `SelfServiceSignupController*.cs`, `AccountSetupController.cs`.
- **WebAuthn / FIDO2 Passkeys (`GAP-05`):**
  - `PasskeyController.cs`, `Fido2PasskeyService.cs` (`L1–217`), `.Registration.cs` (`L1–263`), `.Assertion.cs` (`L1–221`), `WebAuthnOptions.cs` (`L1–62`), `AdminPasskey.cs` (`L1–107`), `AdminPasskeyConfiguration.cs` (`L1–41`), `WebAuthnChallenge.cs` (`L1–60`).
  - `CompletePasskeyRegistrationCommandHandler.cs:144–161` persists `CredentialId`, `PublicKey`, `SignatureCounter`, `Aaguid`, `DeviceName`, `AttestationType`, `Transports`, `IsDiscoverable`, `AttachmentMode`, `DeviceType`, `IsBackedUp`, `UserHandle` — **`AdminPasskey` does NOT persist `RpId` or `Origin`**.
  - Production `appsettings.Production.json:469–484` fixes `WebAuthn:RpId = "admin.scripe.org"`, `AllowedRpIds = ["admin.scripe.org"]`, `Origin = "https://admin.scripe.org"`, `AllowedOrigins = ["https://admin.scripe.org", "https://scripe.admin.scripe.org", "https://*.admin.scripe.org"]` (Development `appsettings.Development.json:40–57` uses `localhost` + `admin.scripe.org`).
  - `Fido2PasskeyService.ResolveAndValidateRpId` (`Fido2PasskeyService.cs:163–216`) accepts only hosts equal to or subdomain-matching an entry in `[RpId, ..AllowedRpIds]` (throws `InvalidOperationException` on custom domains or `auth.scripe.org`).

### 4.2 Token, Cookie, CORS, CSRF, Proxy & Frontend Session Stack
- **Branding & Cookie Names (`BrandingSettings.cs:8–46`, `branding.ts:11–45`):**
  - Backend: `CookiePrefix = "scripe"` (Prod `appsettings.Production.json:342` -> `scripe_refresh_token`, `scripe_auth_state`, `scripe.oidc.session`; default fallback `scr_*` when prefix is `"scr"` — note `branding.ts:37–41` declares `"scr_refresh_token"`, `"scr_auth_state"`, `"scr.oidc.session"`).
- **Cookie & Middleware Transport (`AuthCookiePolicy.cs:1–280`, `CookieAuthMiddleware.cs:1–400`):**
  - `AuthCookiePolicy.cs:54–56,97–104`: In non-Dev, refresh cookies are issued on `api.scripe.org` as host-only cookies (no `Domain` attribute) with `HttpOnly; Secure; SameSite=None`. `CookieAuthMiddleware` strips `refreshToken` from JSON bodies on login/refresh and sets `Set-Cookie` automatically.
- **Static CORS & CSRF (`GAP-02`):**
  - `CorsConfiguration.cs:39–83,126–135` & `CorsOriginValidator.cs:20–70` check only static `Cors:AllowedOrigins` (`appsettings.Production.json:34–41`: `scripe.org`, `www.scripe.org`, `admin.scripe.org`, `scripe.admin.scripe.org`, `*.admin.scripe.org`, `scripe-frontend-amber.vercel.app`).
  - `CsrfMiddleware.cs:563–580,233,377–383` copies static `Cors:AllowedOrigins` once at startup into `CsrfOptions.TrustedOrigins`, rejecting cross-origin custom-domain mutations with `403 CSRF_UNTRUSTED_ORIGIN` (`L248–259`).
  - `ITenantDomainRepository.GetByDomainAsync` is currently invoked ONLY in `AddTenantDomainCommandHandler.Validation.cs`, `UpdateTenantDomainCommandHandler.cs`, `ResolveTenantByDomainQueryHandler.cs`, and `ExternalRedirectUriValidator.cs` — never in CORS or CSRF.
- **Reverse Proxy & Edge Verification:**
  - `ForwardedHeadersConfiguration.cs` (`L1–194`) and `CloudflareOriginVerificationMiddleware.cs` (`L1–126`) ensure `Request.Scheme` (`https`) and `Request.Host` (`api.scripe.org`) remain authoritative behind Cloudflare/Render proxies (`MiddlewarePipeline.cs:1–334`).
- **Frontend Session & Routing:**
  - `SecureTokenService` (`secure-token-service.ts:21–100`): Access tokens live **in-memory only** (`_accessToken`, `_tokenExpiry`); page reloads rely on `httpOnly` refresh cookie via `/auth/*/refresh`.
  - `useAppStore.ts:73–80,160–181,210–250`: Writes client UX hint cookie `scr_auth_state` (`proxy.ts:27,45`) and persists `user`, `permissions`, `roles`, `tenantCode` under a single origin-wide `localStorage["app-storage"]`.
  - `route-guard.tsx` (`L1–913`), `redirect-safety.ts` (`L1–253`), `useTenantResolution.ts` (`L1–183`), `api-factory.ts` (`L1–214`), `api.service.ts` (`L1–300`), `use-auth-refresh.ts` (`L1–144`), `broadcast-auth.ts` (`L1–165`), `useAuthLogout.ts` (`L1–81`), `next.config.ts` (`L1–134`).

---

## 5. Local Non-Production Sandbox IdP Credential Audit (Boolean-Only)

Read-only boolean presence audit across `SCRIPE-Backend/src/Host/API/appsettings.local.json`, `SCRIPE-Backend/src/Host/API/.env`, `dotnet user-secrets` (`API`), `SCRIPE-Frontend/.env.local`, and `SCRIPE-Frontend/.env` (**ZERO secret values accessed or recorded**):

| Provider / Credential Category | Real Non-Prod Credentials Present Locally? | Non-Secret Config / Notes |
|---|---|---|
| Google OAuth2 / OIDC (`ExternalAuth:Google`) | `false` | Empty / unconfigured locally |
| Microsoft Entra ID (`ExternalAuth:Microsoft`) | `false` (`ClientId` & `ClientSecret` absent) | Non-secret `TenantId = "common"` only |
| GitHub OAuth2 (`ExternalAuth:GitHub`) | `false` | Empty / unconfigured locally |
| Apple Sign-In (`ExternalAuth:Apple`) | `false` | Empty / unconfigured locally |
| Facebook Login (`ExternalAuth:Facebook`) | `false` | Empty / unconfigured locally |
| External SAML IdP Test Certs / Metadata | `false` | Deterministic dev placeholder rows exist only in `IdentityDevDataSeeder.ExternalAuth.cs` |

**Implication:** Unmocked Stage 4 browser UAT against external IdPs (Google/Microsoft/GitHub/SAML) requires either provisioning real sandbox client credentials in `.env` / `user-secrets` or running a deterministic local OIDC/SAML test harness IdP alongside live API/FE servers.

---

## 6. Verified Root-Cause Analysis (`GAP-01`..`GAP-05`) & Doc Drift

### `GAP-01` — Per-Origin Dynamic Redirect URIs, Missing Central `GET /api/v1/auth/oidc/callback`, and Browser-Bound `sessionStorage` State
- **Root Cause:**
  1. `OidcClientController.cs:125` defines only `[HttpPost("callback")]` and lacks `[HttpGet("callback")]`; `OidcClientController.cs:111–116` echoes `CodeVerifier` and `State` back to the browser even though `OidcClientService.cs:90–103` persists them server-side in `ExternalAuthStateTicket`.
  2. `SsoRepository.ts:29–30,53–55` defaults `redirectUri` to `${window.location.origin}/sso/callback` and writes `sso_code_verifier`, `sso_state`, `sso_provider_id`, and `sso_linking` (`useExternalLoginsViewModel.ts:60–81`) into origin- and tab-bound `sessionStorage`.
  3. `CallbackUrlCard.tsx:54` & `TenantIdentityProviderDialog.tsx:99` instruct admins to register per-origin `${window.location.origin}/sso/callback` URIs.
- **Impact:** Multi-tenant subdomains (`*.admin.scripe.org`) and verified custom domains (`club.com`) fail central OIDC/OAuth2 because IdPs reject unregistered dynamic redirect URIs, and redirecting through `https://auth.scripe.org` strands `sessionStorage` on the originating host.

### `GAP-02` — Static Startup-Only CORS & CSRF Origin Validation Blocking Verified Custom Domains
- **Root Cause:**
  1. `CorsConfiguration.cs:39–83,126–135` & `CorsOriginValidator.cs:20–70` evaluate origins strictly against static `Cors:AllowedOrigins` (`appsettings.Production.json:34–41`).
  2. `CsrfMiddleware.cs:563–580,233,377–383` copies the same static `Cors:AllowedOrigins` list once at startup into `CsrfOptions.TrustedOrigins` and rejects any unlisted cross-origin mutation with `403 CSRF_UNTRUSTED_ORIGIN` (`L248–259`).
  3. Neither component queries `ITenantDomainRepository` (unlike `ExternalRedirectUriValidator.cs:1–134`).
- **Impact:** Any tenant accessing SCRIPE via a verified custom domain (`https://portal.club.com`) fails CORS preflight and CSRF origin verification in production.

### `GAP-03` — Third-Party Refresh Cookie (`SameSite=None`) on Custom Domains & Hardcoded `FrontendBaseUrl` in SCRIPE-as-IdP
- **Root Cause:**
  1. `AuthCookiePolicy.cs:54–56,97–104` sets `RefreshTokenCookie` as a host-only cookie on `api.scripe.org` (`SameSite=None; Secure; HttpOnly`). While `auth.scripe.org`, `admin.scripe.org`, and `*.admin.scripe.org` are same-site (`scripe.org` eTLD+1) with `api.scripe.org`, custom domains (`club.com`) are cross-site; Safari ITP and privacy-restricted browsers block/partition the `api.scripe.org` cookie on `fetch(..., { credentials: "include" })` during `/auth/*/refresh`.
  2. `OidcLoginController.cs:68–73` and `OidcServerController.cs:196–200` bind SCRIPE-as-IdP interactive login and `/authorize` consent redirects to `Tenancy:FrontendBaseUrl` / `OpenIddict:FrontendBaseUrl` (`https://admin.scripe.org`), preventing canonical `https://auth.scripe.org` SSO decoupling without altering issuer/discovery contracts.

### `GAP-04` — Asymmetric SAML/OIDC Handoff, Non-Atomic Consumption, Unhashed Cache Keys & Dropped Return Context
- **Root Cause:**
  1. `SamlClientController.cs:170–194` caches unhashed `saml-login-code:{code}` (2m TTL), and `CompleteSamlLoginCommandHandler.cs:46–60` executes non-atomic `GetAsync` + unconditional `RemoveAsync` before checking `pending.State == request.State` (lacking `ExternalAuthStateStore`'s SHA-256 hashing + `TryAddAsync` consumed marker). Workspace selection (`ProcessOidcCallbackCommandHandler.WorkspaceAndLink.cs:26–44`) also uses unhashed `sso-login-selection:{tempToken}`.
  2. `ExternalAuthStateTicket.cs:39` stores only `ReturnOrigin` (omitting `ReturnPath`, `TargetTenantId`/`TenantCode`, `StaySignedIn`, `ExpectedAdminId`), and `OidcClientService.CreateChallengeAsync` (`L90–103`) does not capture `ReturnOrigin`.
  3. Frontend callback classification (`SsoRepository.ts:63`, `ssoCallbackHandlers.ts:21,56–58`) trusts client `sessionStorage["sso_linking"]` instead of authoritative server-bound `purpose`.
  4. `AuthenticateExternalSamlUserCommandHandler.cs:125` calls `GetByEmailAsync(email, provider.TenantId)` (`AdminRepository.cs:96–98`), preventing global (`TenantId == null`) SAML providers from matching tenant admins or offering workspace selection.

### `GAP-05` — Coupled Logout Semantics, Per-Origin Single-Slot Principal State, Missing Tab Broadcast & WebAuthn RP ID Incompatibility
- **Root Cause:**
  1. `AdminAuthController.Logout` (`L109–148`) and `UserAuthController.Logout` (`L144–179`) clear both `{CookiePrefix}_refresh_token` and `scr.oidc.session` unconditionally (`AuthCookiePolicy.ClearSessionCookies`), whereas `OidcLoginController.Logout` (`L146–156`) clears only `OidcSession`.
  2. `useAuthLogout.ts:39–61` never invokes `authBroadcast.broadcastLogout()` and always navigates to local `/login?_tenant=${code}` (wrong on centralized `auth.scripe.org` and custom domains).
  3. `useAppStore.ts:211` uses a single global `localStorage["app-storage"]` key per origin, causing overlapping tabs/principals on the same origin to overwrite each other's snapshot; `useSsoCallbackHandler.ts` omits `authBroadcast` login notifications and `defaultRedirectPath` normalization.
  4. `WebAuthnOptions` (`appsettings.Production.json:469–484`) binds `RpId` and `AllowedRpIds` strictly to `admin.scripe.org`, and `AdminPasskey` (`AdminPasskey.cs:12–107`) has no `RpId` column. Existing `"admin.scripe.org"` passkeys cannot be asserted on `https://auth.scripe.org` (W3C WebAuthn §5.4.3 forbids parent/sibling RP ID mismatch) or custom domains (`Fido2PasskeyService.cs:163–216`).

### Documentation Drift Note (`DOC-DRIFT`)
- `docs-export/both/en/book.md:39856` and `IdentityProvider.cs:29` still refer to SAML 2.0 as `"Planned"` / `"(future)"`, whereas both SAML 2.0 Client (`SamlClientController`, `SamlClientService`) and SAML 2.0 Server (`SamlServerController`, `SamlServerService`) are implemented and unit-tested (`SamlProtocolServicesTests.cs`, `SamlControllersTests.cs`).
- `book.md:4446,4496,6460` cites `10m`/`15m` token lifetimes and `15m` JWT default vs. actual `Jwt:ExpiryMinutes = 30` (`appsettings.json:491`, `appsettings.Production.json:387`) dynamically overridden by `ISecurityPolicyService`.

### Verified Existing Security & Protocol Test Coverage
- **Backend:** `tests/Identity.Application.Tests/Auth/OidcClientAndCallbackSecurityTests.cs`, `OidcPrincipalAndVerificationSecurityTests.cs`, `ExternalAuthTicketAndMfaPolicyTests.cs`, `SamlProtocolServicesTests.cs`, `CompleteSamlLoginCommandHandlerTests.cs`, `AuthenticateExternalSamlUserCommandHandlerTests.cs`, `IdentityProviderCrudAndScopeTests.cs`, `Fido2PasskeyServiceTests.cs`, `PasskeyHandlersTests.cs`, `OidcSessionCookiePolicyTests.cs`, `tests/API.UnitTests/Security/AuthCookiePolicyTests.cs`, `CorsProductionConfigurationTests.cs`, `tests/API.IntegrationTests/Security/CorsOriginValidatorTests.cs`, `tests/API.UnitTests/Controllers/SamlControllersTests.cs`, `OidcServerAndUserVerificationSecurityTests.cs`.
- **Frontend:** `src/core/common/__tests__/security-hardening.test.ts`, `src/core/providers/__tests__/auth-redirect-and-store.test.ts`, `src/modules/shared/auth/core/__tests__/auth-cleanup-and-impersonation.test.ts`, `src/modules/shared/auth/signin/src/presentation/__tests__/useSsoCallbackHandlers.test.ts`, `SsoProviderButtons.test.tsx`, `usePasskeyLoginViewModel.test.tsx`, `src/modules/admin/identity/oauth-apps/src/presentation/__tests__/OAuthConsentView.test.tsx`.
