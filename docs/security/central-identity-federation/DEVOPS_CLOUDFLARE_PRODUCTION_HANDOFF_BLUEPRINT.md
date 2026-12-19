# SCRIPE Central Identity Federation — DevOps & Cloudflare Production Handoff Blueprint

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document Status:** Code-Verified Production Infrastructure & Edge Configuration Blueprint  
**Owner:** `devops-release` (Architecture & DevOps Handoff) · Partnering with `@fed-architect` & `@sec-architect`  
**Branch:** `feat/central-identity-federation`  
**Related Docs:** [`CENTRAL_AUTH_DEPLOYMENT_GUIDE.md`](./CENTRAL_AUTH_DEPLOYMENT_GUIDE.md) · [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) · [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md) · [`SECURITY_DEPLOYMENT_VERIFICATION.md`](../enterprise-assurance/SECURITY_DEPLOYMENT_VERIFICATION.md)

---

## 0. Production Readiness Summary, Live Blockers & Hardened Baseline

### 0.1 Verified Application & Multi-DB Readiness
1. **WebAuthn `UserVerification` & Decision 2 Lock (`564000da8`):**
   - `WebAuthn:UserVerification` is `"required"` across all 7 `SCRIPE-Backend/src/Host/API/appsettings*.json` files (`appsettings.json:609`, `appsettings.Production.json:503`, `appsettings.Development.json:84`, `appsettings.local.json:412`, `appsettings.example.json:533`, `appsettings.Oracle.example.json:463`, `appsettings.PostgreSQL.example.json:470`) and `WebAuthnOptions.cs:61`.
   - `Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration` remains **`false`** across all `appsettings*.json` configs and `CentralFederationOptions.cs:35` (Decision 2).
2. **Startup Fail-Closed Guards, SSO Login CSRF (`ASVS V10.2.2`) & Full Custom-Domain Relay Parity (`564000da8`, `e3eac6f66`, `3ab7553fb`, `913c473b7`, `5cb6e7316`, `ba2e85344`, `efcacddc8`, `c081fded9`, `ead632a6a`, `9ca1916e9`, `ac5955af2`, `f93fc3533`, `be2b8783b`, `a2e951352`):**
   - `CentralFederationSecretValidator.cs:45-141` & `DataProtectionConfiguration.cs` fail closed at startup outside `Development`/`Testing` if:
     - `RateLimiting:Enabled` is `false`
     - `AllowedHosts` is `"*"`
     - `Saml:SpBaseUrl` or `Saml:IdpEntityId` is missing or placeholder
     - `EnableCustomDomainFirstPartySessionRelay` is `true` and `SessionRelayHmacSecret` is missing, `< 32` chars, placed in `appsettings.Production.json`, or matches `change-this*`, `SCRIPE_DEV_*`, `*not_for_production*`, or known dev keys (`InternalApiKeyProvider.IsKnownDevelopmentOrPlaceholderKey`)
     - Neither `Cache:Mode == "Redis"` nor `DataProtection:KeyDirectory` is configured, or the Data Protection key material (`DataProtection:EncryptionKey` or fallback `IdEncryption:Key`) is `< 32` chars or matches dev/placeholder patterns (`8968bee3b`).
   - `RateLimitingConfiguration` (`564000da8`) activates `GlobalLimiter` (`GlobalLimit`/min) and partitions custom-domain relay traffic by HMAC-authenticated `X-Scripe-Session-Relay-Client-Ip` (`SessionRelayAuthenticator.AuthenticatedContextKey == true`), preventing Vercel egress IP bucket collapse.
   - `OidcLoginController.cs:155-271` adds `POST ~/oidc/logout` and blocks subresource/untrusted cross-site `GET ~/oidc/logout` (`403 OIDC_LOGOUT_CSRF_BLOCKED`).
   - **First-Party SSO Login CSRF (`ASVS V10.2.2` — Safari ITP / Firefox ETP Safe):** Next.js `POST /api/auth/sso/bind` & `POST /api/auth/sso/consume-binding` (`f93fc3533`, `a2e951352`) mint & correlate a first-party `__Host-scripe_sso_nonce` (`HttpOnly; Secure; SameSite=Lax`) across multi-hop `/sso/continue` workspace/2FA continuations; Backend `GET /api/v1/auth/oidc/start` (`ead632a6a`, `9ca1916e9`) sets `__Host-scripe_oidc_tx` (dev plain-HTTP `scripe_oidc_tx` gated strictly to `IsDevPlainHttp()`), enforces mandatory `Origin` (`403 MISSING_CALLER_ORIGIN`) + `browserBindingNonce` match (`403 SSO_LOGIN_CSRF_MISMATCH`) on `POST /api/v1/auth/sso/handoff`, fails closed on cross-tenant/unbound workspace selection (`FED-WS-01`), and fails closed when `ITenantDomainRepository` is unavailable (`ac5955af2` aligns `ProcessOidcCallbackCommandValidator` for `CentralStateOnly`).
   - **Full 14-Mode Custom-Domain BFF Micro-Relay Parity (Zero Third-Party Cookies):** `CookieAuthMiddleware.Relay.cs` (`564000da8`, `c081fded9`) + `session-establish-modes.ts` / `establish/route.ts` / `logout/route.ts` (`f93fc3533`, `be2b8783b`, `a2e951352`) enforce strict allowlisted modes (`400 invalid_establish_mode` for unknown modes) across default `sso-handoff`, `admin-login`, `admin-2fa`, `user-2fa`, `magic-link-verify`, `phone-otp-verify`, `passkey-verify`, `workspace-selection`, `qr-status` (`GET`), `force-change-password`, `change-password`, `impersonate`, `stop-impersonation`, and `revoke-other-sessions`, forwarding `Authorization` & `X-Sudo-Token`, injecting `__Host-scripe_refresh_token` for rotations, enforcing `X-Scripe-Relay-Refresh-MaxAge: 0` ephemeral parity, `cf-connecting-ip`/`x-vercel-forwarded-for`/rightmost non-private `x-forwarded-for`, `host` authority preference, `redirect: "manual"` + 10s timeout, and `502 missing_relay_refresh_token` fail-closed handling. `c081fded9` scopes `/2fa/verify` `scr.oidc.session` preservation strictly to pending-ticket external SSO flows.
   - **Safe Security Defaults (`ba2e85344`, `efcacddc8`):** `IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `VerificationSettings.PasswordResetExpirationMinutes = 10` & `CodeLength` `6..10` (`ValidateOnStart()` + `OtpService` runtime guard), `TenancySettings` `_scripe-verify` / `nxr_` defaults, and `AssignPermissionsToRoleCommand` Sudo protection.
3. **Multi-DB Identity Migration Parity (`9aedf12b9`):**
   - Verified `0` errors across `--idempotent` fresh + replay execution on **Oracle 21c XE (`XEPDB1`)** (`IDENTITY` schema casing aligned across EF configs & migrations), **SQL Server 2025 Express** (deferred `EXEC(N'...')` `RpId` backfill), and **PostgreSQL 18**.
4. **Multi-Replica Encrypted Shared `IDataProtectionProvider` Key-Ring (`8968bee3b` — Single-Replica Limitation Resolved):**
   - `TfaService.cs` (`$tfa1$`) encrypts via `IIdEncryptionService` (`IdEncryption__Key`, AES-GCM) and `$h1$` backup codes use `Verification__VerifierKey` — both survive container restarts cleanly.
   - `OidcServerController.cs` (`OidcConsent.Ticket`) and `OidcSession` (`AddCookie`) now persist their ASP.NET Core `IDataProtectionProvider` key-ring into shared Redis (`"{Cache:InstanceName}{DataProtection:RedisKey}"`, default `SCRIPE:dataprotection:keys`) via `RedisDataProtectionXmlRepository` (`DtdProcessing.Prohibit`, `XmlResolver = null`), encrypted at rest with AES-256-GCM (`AuthenticatedXmlEncryptor`/`Decryptor`, AAD `"scripe:dataprotection:xmlkey:v1"`, zero plaintext `<masterKey>`) using HKDF-SHA256 derived from optional `DataProtection__EncryptionKey` (falling back to `IdEncryption__Key`) plus `DataProtection__PreviousEncryptionKeys` for zero-downtime key rotation. **Multi-replica horizontal scaling and rolling restarts are fully supported with zero session or OIDC consent invalidation.**

### 0.2 External Production Blockers (DevOps Action Required)
1. **`[LIVE BLOCKER]` `auth.scripe.org` Missing DNS & Vercel Domain (`ENOTFOUND`):**
   - `scripe.org` (`216.198.79.1`) and `admin.scripe.org` (`CNAME 215c51dc93704f1b.vercel-dns-017.com`) are live on Vercel, whereas `auth.scripe.org` returns `ENOTFOUND` (`REAL_PROVIDER_INTEGRATION_RUNBOOK.md §1.2`).
   - **Action:** Attach `auth.scripe.org` to the Vercel `SCRIPE-Frontend` project and create its Cloudflare DNS `CNAME`.
2. **`[LIVE BLOCKER]` `api.scripe.org` Ignoring `X-Forwarded-Proto: https` (`HTTP 400 ID2083`) & Railway Origin Drift (`#344`):**
   - Live probe by `@sec-infra` (`2026-11-24T08:29-08:32Z`) confirmed `https://scripe-backend.onrender.com/health/ready` returns `503` (`x-render-routing: suspend-by-user`), while **`https://api.scripe.org/health/ready` is served via Cloudflare -> Railway** (`Server: cloudflare`, `x-railway-edge: cdg1`, `x-railway-request-id`), and `GET https://api.scripe.org/.well-known/openid-configuration` still returns `400 ID2083` from an older build.
   - `SCRIPE-Backend/src/Host/API/appsettings.Production.json` omits `ForwardedHeaders`, inheriting `appsettings.json:72-78` (`KnownProxies: []`, `KnownNetworks: []`, `ForwardLimit: 1`, `TrustLoopback: false`). `ForwardedHeadersConfiguration.cs:178-181` safely fails closed by adding `IPAddress.None`, so Railway's internal ingress hop leaves `Request.Scheme == "http"` and `RemoteIpAddress == <Railway Edge IP>`, causing:
     - `GET https://api.scripe.org/.well-known/openid-configuration` -> `HTTP 400 ID2083 ("This server only accepts HTTPS requests.")`
     - `GET https://api.scripe.org/api/v1/auth/saml/metadata` -> `entityID="http://api.scripe.org/api/v1/auth/saml/metadata"`
     - IP-partitioned rate limiters and `TrustedCidrEnforcementMiddleware` collapsing every global client onto the edge proxy IP.
   - **Action:** Deploy `feat/central-identity-federation` to **Railway** (and update `appsettings.Production.json:11` / `AllowedHosts` from suspended `scripe-backend.onrender.com` to `api.scripe.org;<railway-service>.up.railway.app`), and configure `ForwardedHeaders__KnownNetworks__0` (Railway internal ingress CIDR) + `ForwardedHeaders__ForwardLimit=2` in Railway environment variables.
3. **`[LIVE STALE DEPLOY]` Vercel `SCRIPE-Frontend` Deployment Drift (`#344`):**
   - Live `https://admin.scripe.org/login` / `https://scripe.admin.scripe.org/login` currently serve an older Vercel build (`next.config.ts` CSP/XFO/XCTO/RP/PP headers absent on live `GET /login`). Trigger a fresh Vercel production deploy from `feat/central-identity-federation` alongside `auth.scripe.org` attachment.
4. **`[EXTERNAL IDPs]` Real Cloud IdP Credentials (Decision 4):**
   - Provision real OAuth2/OIDC/SAML credentials outside git per [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md).

---

## 1. Cloudflare DNS, Proxy, SSL/TLS, HSTS, WAF & Trusted Proxy Topology

### 1.1 DNS Records & Proxy Mode (Orange vs. Grey Cloud)

| Hostname | DNS Record Type & Target | Cloudflare Proxy | Hosting Target & Rationale |
|---|---|---|---|
| `api.scripe.org` | `CNAME` -> `<railway-service>.up.railway.app` *(legacy `scripe-backend.onrender.com` is suspended `503`)* | **Orange Cloud (Proxied — REQUIRED)** | Railway (`SCRIPE-Backend`, observed `x-railway-edge: cdg1`). `appsettings.Production.json:26` sets `GeoIp:RequireCloudflareOriginVerification=true`; **non-health requests fail with `403` unless Cloudflare injects `X-Scripe-Origin-Verify`**. |
| `admin.scripe.org` | `CNAME` -> `215c51dc93704f1b.vercel-dns-017.com` | **Grey Cloud (DNS-only — Recommended)** | Vercel (`SCRIPE-Frontend`). Matches existing live DNS (`64.29.17.1`). Vercel terminates TLS and routes Next.js without double-proxy header conflicts. |
| `auth.scripe.org` | `CNAME` -> `<vercel-project-dns-target>` *(same as `admin.scripe.org`)* | **Grey Cloud (DNS-only — Recommended)** | Vercel (`SCRIPE-Frontend`). Same Next.js deployment as `admin.scripe.org`; hosts `/login`, `/authorize`, `/sso/continue`. |
| `*.admin.scripe.org` | `CNAME` -> `<vercel-project-dns-target>` | **Grey Cloud (DNS-only)** | Vercel wildcard workspace subdomains (`{code}.admin.scripe.org`). Grey Cloud avoids Cloudflare non-wildcard proxy cert limits on 4th-level subdomains. *(If Orange Cloud is later required, Cloudflare Advanced Certificate Manager is mandatory for `*.admin.scripe.org`.)* |
| `scripe.org` / `www.scripe.org` | Existing Vercel `A` (`216.198.79.1`) / `CNAME` | **Grey Cloud (DNS-only)** | Vercel marketing/apex (`308 -> https://www.scripe.org/`). |
| `media.scripe.org` | Cloudflare R2 Custom Domain | **Orange Cloud (Proxied)** | Cloudflare R2 bucket `scripe-prod-media` (`BlobStorage:RequestPath=https://media.scripe.org`). |
| `mail.scripe.org` (MX/SPF/DKIM) | Resend DNS records | **Grey Cloud (DNS-only — REQUIRED)** | Mail verification/MX records must never be proxied. |
| `{customDomain}` *(tenant-owned)* | Tenant `CNAME` -> `admin.scripe.org` + `TXT _scripe-verify.{domain} = nxr_<token>` | *Customer's DNS* | Attached as custom domains on Vercel. `VerifiedOriginEvaluator` & `ExternalRedirectUriValidator` dynamically admit active verified HTTPS tenants (`GAP-02`). |

> **Railway Custom Domain & Health Probe Requirement (replacing legacy Render):**
> - Attach `api.scripe.org` in Railway -> **Service Settings -> Networking -> Custom Domain**.
> - Set Railway's **Healthcheck Path** to **`/health/ready`** (or `/health/live`).  
>   *Why:* `CloudflareOriginVerifier.BypassPaths` (`CloudflareOriginVerifier.cs:41-46`) exempts ONLY `/health/live`, `/health/ready`, and `/health/startup` from `X-Scripe-Origin-Verify`. `/health` requires JWT auth AND is not bypassed.

### 1.2 Cloudflare SSL/TLS, Edge Certificates & HSTS (`scripe.org` Zone)

Apply in **Cloudflare Dashboard -> SSL/TLS**:
1. **Overview -> Encryption Mode:** **Full (Strict)** *(Never use Flexible — Flexible sends plain HTTP to Railway, breaking OpenIddict `ID2083` and causing redirect loops).*
2. **Edge Certificates:**
   - **Always Use HTTPS:** `ON`
   - **Minimum TLS Version:** `TLS 1.2` *(with TLS 1.3 `ON`)*
   - **Automatic HTTPS Rewrites:** `ON`
3. **HTTP Strict Transport Security (HSTS):**
   - **Enable HSTS:** `ON`
   - **Max Age Header (`max-age`):** `12 months (31536000)` *(minimum `6 months` for preload)*
   - **Apply HSTS policy to subdomains (`includeSubDomains`):** `ON` *(after verifying `auth.scripe.org` and all active `*.scripe.org` hosts serve valid HTTPS)*
   - **Preload:** `ON` *(only once all subdomains are verified HTTPS permanently)*
   - **No-Sniff Header (`X-Content-Type-Options: nosniff`):** `ON`
   - *App-Layer Security Headers (`118982aab`, `ed2a07b3e`):* `SCRIPE-Backend` (`HostConfiguration.cs:92-102` + `SecurityConfiguration.cs:39-174`) sets `AddServerHeader = false`, 365-day HSTS (`IncludeSubDomains`), indexer-based headers (zero duplicates), `X-XSS-Protection: 0`, `Cross-Origin-Opener-Policy: same-origin`, endpoint-scoped SAML POST-binding CSP (`OnStarting`), post-`UseAuthorization()` Hangfire dashboard, and `PlatformAdminPolicy`-gated `/metrics`. `SCRIPE-Frontend` (`src/proxy.ts` + `src/core/config/security-headers.ts` + `next.config.ts`) sets `Strict-Transport-Security: max-age=31536000; includeSubDomains` outside dev, per-request nonce `Content-Security-Policy`, `Cross-Origin-Opener-Policy: same-origin-allow-popups`, `X-Frame-Options: DENY` (`SAMEORIGIN` strictly on `/studio-preview*` & `/dashboard-preview*`), and `productionBrowserSourceMaps: false`.

### 1.3 Cloudflare Origin Verification, Cache Bypass & WAF Rules (`api.scripe.org`)

1. **Request Header Modification Transform Rule (Origin Lockout — MANDATORY):**
   - **Cloudflare -> Rules -> Transform Rules -> Modify Request Header -> Create rule**
   - **Rule name:** `SCRIPE API Origin Verification`
   - **When incoming requests match (Custom filter expression):**
     ```text
     (http.host eq "api.scripe.org")
     ```
   - **Then -> Set static:**
     - **Header name:** `X-Scripe-Origin-Verify`
     - **Value:** `<exact secret matching Railway GeoIp__OriginVerificationSecret>`
   - *Security effect:* Cloudflare overwrites any client-supplied `X-Scripe-Origin-Verify` header. Direct requests to `https://<railway-service>.up.railway.app` lack the secret and are rejected `403` by `CloudflareOriginVerificationMiddleware.cs`.

2. **Cache Rule (Zero Caching on Auth & API):**
   - **Cloudflare -> Caching -> Cache Rules -> Create rule**
   - **Expression:** `(http.host eq "api.scripe.org")`
   - **Settings:** **Cache eligibility = Bypass cache**
   - *(If `auth.scripe.org` or `admin.scripe.org` are ever Orange-Clouded, also add a Cache Bypass rule for `/api/auth/*`, `/sso/*`, `/login`, `/authorize`, `/account/*`, and disable Auto Minify, Rocket Loader, and Email Address Obfuscation.)*

3. **WAF & Rate-Limiting Rules (Cloudflare Edge Supplementing ASP.NET Core):**
   - **WAF Managed Ruleset Exception for SAML 2.0 ACS & SSO:**
     - **Cloudflare -> Security -> WAF -> Managed rules -> Add exception**
     - **Expression:**
       ```text
       (http.host eq "api.scripe.org" and http.request.method eq "POST" and (starts_with(http.request.uri.path, "/api/v1/auth/saml/acs/") or http.request.uri.path eq "/api/v1/auth/saml/sso"))
       ```
     - **Action:** Skip **Cloudflare Managed Ruleset** / **Cloudflare OWASP Core Ruleset** body inspection only *(prevents false-positive XSS/XML blocks on Base64 `SAMLResponse` / `SAMLRequest` form POSTs; `SamlClientService` enforces cryptographic X.509 signature + single-use `RelayState` + `InResponseTo`)*.
   - **Cloudflare Edge Rate Limiting Rules:**
     - **Rule 1 (Auth Brute-Force Edge Ceiling):**
       - Expression:
         ```text
         (http.host eq "api.scripe.org" and http.request.method eq "POST" and (http.request.uri.path in {"/api/v1/auth/admin/login" "/api/v1/auth/user/login" "/api/v1/auth/admin/2fa/verify" "/api/v1/auth/user/2fa/verify" "/api/v1/auth/sso/handoff" "/api/v1/auth/passkeys/authentication/begin" "/api/v1/auth/passkeys/authentication/verify" "/api/v1/auth/admin/request-password-reset" "/api/v1/auth/user/request-password-reset"}) and not any(http.request.headers["x-scripe-session-relay-sig"][*] ne ""))
         ```
       - Characteristic: IP (`ip.src`) · Threshold: `30 requests per 1 minute` · Action: `Block (429)` for `60s`.
       - *Why exclude `X-Scripe-Session-Relay-Sig` from IP-keyed edge limiting:* Next.js custom-domain relay requests originate from Vercel's shared egress IPs; ASP.NET Core (`564000da8`) authenticates the HMAC signature and rate-limits by `X-Scripe-Session-Relay-Client-Ip`.
     - **Rule 2 (Discovery/Callback Flood Guard):**
       - Expression: `(http.host eq "api.scripe.org" and starts_with(http.request.uri.path, "/api/v1/auth/"))`
       - Characteristic: IP (`ip.src`) · Threshold: `300 requests per 1 minute` · Action: `Managed Challenge` or `Block (429)`.

### 1.4 `X-Forwarded-*` Trusted Proxy Configuration (ASP.NET Core + Railway + Cloudflare)

`ForwardedHeadersConfiguration.cs:123-184` configures **strictly** `ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto` (intentionally **excluding `XForwardedHost`** to prevent host spoofing) and runs **first** in `MiddlewarePipeline.cs:56`.

Because Railway terminates TLS at its own edge proxy (`Client -> Cloudflare -> Railway Edge -> Kestrel:8080`), Kestrel's TCP `RemoteIpAddress` is **Railway's internal edge proxy IP** (not Cloudflare's public IP):
- Set:
  ```dotenv
  ForwardedHeaders__Enabled=true
  ForwardedHeaders__ForwardLimit=2
  ForwardedHeaders__TrustLoopback=false
  ```
- Configure `ForwardedHeaders__KnownNetworks__0` (and `__1`, etc.) to **Railway's internal edge proxy CIDR(s)** observed on incoming TCP connections to Kestrel (verify the exact `RemoteIpAddress` in Railway logs on a probe request before finalizing, and never set `0.0.0.0/0`!).
  - *Self-hosted / Docker Nginx alternative:* Configure the immediate proxy's IP/CIDR (`KnownProxies__0` / `KnownNetworks__0`) and set `ForwardLimit=2` (`Cloudflare -> Nginx -> Kestrel`).
- *How `X-Forwarded-For` resolves with `ForwardLimit=2`:* Cloudflare appends the real client IP (and sets `CF-Connecting-IP`); Railway edge appends Cloudflare's edge IP; ASP.NET Core `ForwardedHeadersMiddleware` trusts Railway's peer via `KnownNetworks` and peels up to `ForwardLimit=2` hops to set `HttpContext.Connection.RemoteIpAddress`.
- *Next.js Relay BFF (`SCRIPE-Frontend/src/core/services/session-relay-hmac.ts:75-129`, `e3eac6f66`):* `resolveClientIp` prefers `cf-connecting-ip`, `x-vercel-forwarded-for`, `x-real-ip`, and the rightmost non-private `x-forwarded-for` hop; `resolveRequestAuthority` prioritizes `host` over `x-forwarded-host`.

---

## 2. Exact Environment Variables, Secrets, Cookies & Policies

### 2.1 Backend — `SCRIPE-Backend` (`Host/API` on Railway)

> **Startup Fail-Closed Guards (`SecretValidationExtensions.cs` & `CentralFederationSecretValidator.cs`):**
> Outside `Development`/`Testing`, the API refuses to start if any required secret is missing, `< 32` chars, uses `change-this` / `SCRIPE_DEV_*` / `*not_for_production*` / known dev placeholders, or is placed in `appsettings.Production.json`, OR if `RateLimiting:Enabled == false` or `AllowedHosts == "*"`.

#### A. Host, Authority & Central Federation URLs
```dotenv
ASPNETCORE_ENVIRONMENT=Production
AllowedHosts=api.scripe.org;<RAILWAY_SERVICE_DOMAIN>.up.railway.app

Tenancy__PlatformDomain=admin.scripe.org
Tenancy__CnameTarget=admin.scripe.org
Tenancy__VerificationPrefix=_scripe-verify
Tenancy__TokenPrefix=nxr_
Tenancy__FrontendBaseUrl=https://admin.scripe.org
Tenancy__AuthBaseUrl=https://auth.scripe.org

OpenIddict__FrontendBaseUrl=https://auth.scripe.org

Saml__SpBaseUrl=https://api.scripe.org
Saml__IdpEntityId=https://api.scripe.org/api/v1/auth/saml/metadata
```
*(Important: `Saml__SpBaseUrl` also drives the canonical OIDC callback `https://api.scripe.org/api/v1/auth/oidc/callback` in `OidcClientController.cs:124-127`.)*

#### B. Proxy, Cloudflare Origin Verification & GeoIP
```dotenv
ForwardedHeaders__Enabled=true
ForwardedHeaders__ForwardLimit=2
ForwardedHeaders__TrustLoopback=false
ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>

GeoIp__TrustProxyHeaders=true
GeoIp__AllowDebugCountryOverride=false
GeoIp__RequireCloudflareOriginVerification=true
GeoIp__OriginVerificationHeaderName=X-Scripe-Origin-Verify
GeoIp__OriginVerificationSecret=<CSPRNG_SECRET_MIN_32_CHARS_MATCHING_CLOUDFLARE_TRANSFORM_RULE>
```

#### C. Central Federation Feature Flags & Relay Secret (Staged Activation)
```dotenv
# Stage 1: Master switch + Dynamic verified custom-domain CORS/CSRF
Authentication__CentralFederation__Enabled=true
Authentication__CentralFederation__EnableDynamicVerifiedDomainCorsAndCsrf=true

# Stage 2: Atomic SHA-256 handoff ticket + auth.scripe.org OpenIddict UI decoupling
Authentication__CentralFederation__EnableUnifiedHandoffTicket=true
Authentication__CentralFederation__DecoupleIdpInteractiveFrontendUrl=true

# Stage 3: Canonical GET /api/v1/auth/oidc/callback (enable after IdP redirect URIs include api.scripe.org)
Authentication__CentralFederation__EnableCentralOidcGetCallback=true

# Stage 4: Custom-domain BFF HMAC micro-relay (enable after pairing SessionRelayHmacSecret on Railway & Vercel)
Authentication__CentralFederation__EnableCustomDomainFirstPartySessionRelay=true

# DECISION 2 MANDATORY LOCK — MUST REMAIN false
Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false

# Shared S2S HMAC secret — MUST identically match Vercel SCRIPE_SESSION_RELAY_HMAC_SECRET
# Generate via: scripe secrets generate (32-byte lowercase hex = 64 chars)
Authentication__CentralFederation__SessionRelayHmacSecret=<64_CHAR_HEX_CSPRNG_SECRET>
```

#### D. WebAuthn / Passkeys (Dual-RP Readiness, Decision 2 Preserved)
```dotenv
WebAuthn__RpId=admin.scripe.org
WebAuthn__AllowedRpIds__0=admin.scripe.org
WebAuthn__AllowedRpIds__1=scripe.org
WebAuthn__RpName=SCRIPE
WebAuthn__Origin=https://admin.scripe.org
WebAuthn__AllowedOrigins__0=https://admin.scripe.org
WebAuthn__AllowedOrigins__1=https://auth.scripe.org
WebAuthn__AllowedOrigins__2=https://scripe.org
WebAuthn__AllowedOrigins__3=https://scripe.admin.scripe.org
WebAuthn__AllowedOrigins__4=https://*.admin.scripe.org
WebAuthn__Timeout=60000
WebAuthn__ChallengeTtlSeconds=300
WebAuthn__Attestation=none
WebAuthn__UserVerification=required
```

#### E. CORS, Cookies & Rate Limiting (Verified Against `appsettings.Production.json` & `564000da8`)
- **CORS (`Cors:AllowedOrigins`, `appsettings.Production.json:34-43`):**
  - Static origins: `https://scripe.org`, `https://www.scripe.org`, `https://admin.scripe.org`, `https://auth.scripe.org`, `https://scripe.admin.scripe.org`, `https://*.admin.scripe.org` (`AllowCredentials=true`).
  - Dynamic custom domains (`portal.club.com`): evaluated per request via `DynamicVerifiedCorsPolicyProvider` + `VerifiedOriginEvaluator` (60s TTL cache, HTTPS `:443` only, active/verified/non-suspended tenant required, never exposes `X-Scripe-Relay-Refresh-*`).
- **Cookie Domains & Attributes (`AuthCookiePolicy.cs`, `SudoCookieExtensions.cs`, `CsrfMiddleware.Tokens.cs`, `OidcClientController.StartAndBinding.cs`, `session-relay-sso-binding.ts`):**
  - **All cookies are host-only (no `Domain=` attribute is emitted).**
  - On `api.scripe.org`:
    - `scripe_refresh_token` (`Branding:CookiePrefix = "scripe"`): `HttpOnly; Secure; SameSite=None; Path=/` (7d if `staySignedIn`, else session)
    - `scripe.oidc.session`: `HttpOnly; Secure; SameSite=None; Path=/` (30m; protected by shared Redis AES-256-GCM Data Protection key-ring `8968bee3b`; `/2fa/verify` preserves only on pending-ticket external SSO flows `c081fded9`)
    - `__Host-scripe_oidc_tx`: `HttpOnly; Secure; SameSite=Lax; Path=/` (10m OIDC `/start` transaction binding cookie; dev plain-HTTP `scripe_oidc_tx` accepted strictly when `IsDevPlainHttp()` per `9ca1916e9`)
    - `__Host-XSRF-TOKEN`: `Secure; SameSite=None; Path=/` (`HttpOnly=false` for double-submit header `X-CSRF-Token`)
    - `scripe_sudo_token`: `HttpOnly; Secure; SameSite=None; Path=/api`
  - On `https://auth.scripe.org` & `https://{customDomain}` (set by Next.js BFF):
    - `__Host-scripe_sso_nonce`: `HttpOnly; Secure; SameSite=Lax; Path=/` (first-party SSO Login CSRF binding nonce managed by `POST /api/auth/sso/{bind,consume-binding}`; survives multi-hop `/sso/continue` continuations and clears on final redemption `f93fc3533`/`a2e951352`)
    - `__Host-scripe_refresh_token` *(custom domains only)*: `HttpOnly; Secure; SameSite=Lax; Path=/` (value: `<admin|user>|<refreshToken>`; persistent 7d when `X-Scripe-Relay-Refresh-MaxAge > 0`, ephemeral session cookie when `0` / omitted; zero third-party `api.scripe.org` cookies required across all 14 allowlisted establish modes)
- **Rate Limiting (`RateLimitingConfiguration.cs` & `appsettings.Production.json:74-90`):**
  - `RateLimiting__Enabled=true` (enforced fail-closed outside Dev/Testing)
  - `GlobalLimit=1000` (1m via `GlobalLimiter`), `PerIpLimit=200` (1m), `LoginLimit=10` (5m), **`RateLimiting__PasskeyAuthLimit=12`** (15m; aligned with `RateLimitingSettings` default `12` — each WebAuthn ceremony consumes 2 requests `begin` + `verify` and shares `"passkey-auth"` with Sudo, preventing false `429`s after 2 ceremonies), **`RateLimiting__PublicDiscoveryLimit=60`** (1m per `(endpoint, ResolveClientIp)` on pre-auth `/customization/resolve` and `/oidc/providers/*`, `RateLimitingSettings.cs:60`, `330795b63`), `PasswordResetLimit=5` (`PasswordResetWindowMinutes=15`), `TokenRefreshLimit=20` (1m), `MutationLimit=30` (1m), `ReadLimit=200` (1m), `PerUserLimit=100` (1m), `ExportHeavyLimit=5` (1m), `SignupLimit=3` (1h), `PhoneOtpSendLimit=3` (15m), `QrPollLimit=60` (1m).
  - Infrastructure probes (`/health*`, `/metrics`, `/.well-known/*`) skip `__Host-XSRF-TOKEN` issuance (`CsrfMiddleware.CookieRoutes.cs`, `330795b63`), while `/api/*`, `/connect/*`, `/oidc/*`, and `/plugin-api/*` emit `Cache-Control: no-store, no-cache` + `Pragma: no-cache` (`CacheHeadersMiddleware.cs`, `950fca865`/`0085f65df`).

#### F. Mandatory Infrastructure, Crypto & Certificate Secrets (Railway Secret Store Only)
```dotenv
# Persistence & Distributed Cache (Redis REQUIRED in prod for replay/state/handoff & Data Protection key-ring)
Database__Mode=Single
Database__Provider=PostgreSql
Database__ConnectionString=<POSTGRES_CONNECTION_STRING>
Cache__Mode=Redis
Cache__RedisConnectionString=<REDIS_CONNECTION_STRING>

# Shared Encrypted ASP.NET Core Data Protection Key-Ring (Multi-Replica Safe, 8968bee3b)
# DataProtection__EncryptionKey is OPTIONAL: when omitted, derives 32B AES-256-GCM key via HKDF-SHA256 from IdEncryption__Key.
DataProtection__ApplicationName=SCRIPE.Identity
DataProtection__RedisKey=dataprotection:keys
DataProtection__DefaultKeyLifetimeDays=90
# DataProtection__EncryptionKey=<OPTIONAL_DEDICATED_32B_SECRET>
# DataProtection__PreviousEncryptionKeys__0=<PRIOR_KEY_DURING_ROTATION_WINDOW>

# Cryptographic Keys & Fail-Closed Security Defaults (generate via `scripe secrets generate` — min 32 chars each, unique)
Jwt__Secret=<32B_BASE64_SECRET>
IdEncryption__Key=<32B_BASE64_SECRET>
IdEncryption__AllowLegacyPlaintextStringFallback=false
Csrf__Secret=<32B_BASE64_SECRET>
Verification__VerifierKey=<32B_HEX_SECRET>
Verification__CodeLength=6
Verification__PasswordResetExpirationMinutes=10
SignupSecurity__HmacKey=<32B_BASE64_SECRET>
Security__InternalApiKey=<32B_BASE64_SECRET>
CustomFields__EncryptionKey=<32B_BASE64_SECRET>

# OpenIddict + SAML X.509 Certificates (mandatory outside Dev/Testing)
Security__SigningCertificatePfxBase64=<BASE64_PFX>
Security__SigningCertificatePassword=<PFX_PASSWORD>
Security__EncryptionCertificatePfxBase64=<BASE64_PFX>
Security__EncryptionCertificatePassword=<PFX_PASSWORD>

# Email (Resend) & Storage (Cloudflare R2) & Billing (Stripe)
Email__Provider=Resend
Email__Mode=Prod
Email__Resend__ApiKey=<RESEND_API_KEY>
BlobStorage__Provider=Cloudflare
BlobStorage__AwsAccessKey=<R2_ACCESS_KEY>
BlobStorage__AwsSecretKey=<R2_SECRET_KEY>
Stripe__SecretKey=<STRIPE_SECRET_KEY>
Stripe__PublishableKey=<STRIPE_PUBLISHABLE_KEY>
Stripe__WebhookSecret=<STRIPE_WEBHOOK_SECRET>
Stripe__ConnectWebhookSecret=<STRIPE_CONNECT_WEBHOOK_SECRET>
```

---

### 2.2 Frontend — `SCRIPE-Frontend` (Next.js 16 on Vercel)

> **Build-Time Inlining Warning (`env.ts:44`):** `NEXT_PUBLIC_*` variables are baked into the Next.js client bundle at build time. Trigger a **new Vercel production deployment** after setting or updating any `NEXT_PUBLIC_*` variable.

```dotenv
# Public Browser Configuration (Vercel Production Environment)
NEXT_PUBLIC_API_URL=https://api.scripe.org/api
NEXT_PUBLIC_APP_URL=https://admin.scripe.org
NEXT_PUBLIC_AUTH_URL=https://auth.scripe.org
NEXT_PUBLIC_APP_NAME=SCRIPE
NEXT_PUBLIC_File_URL=https://media.scripe.org
# Explicit opt-in telemetry & devtools locks (both default false in prod per 2887eb0cb & env.ts:32):
NEXT_PUBLIC_ENABLE_VERCEL_ANALYTICS=false
NEXT_PUBLIC_ENABLE_DEVTOOLS=false
# Optional comma-separated extra HTTPS redirect origins beyond DB-verified TenantDomains:
# NEXT_PUBLIC_ALLOWED_REDIRECT_ORIGINS=

# Server-Only Runtime Variables (NEVER prefix with NEXT_PUBLIC_)
# CRITICAL: Must point to https://api.scripe.org/api so requests transit Cloudflare
# and receive X-Scripe-Origin-Verify. NEVER point directly to *.up.railway.app or *.onrender.com.
SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api

# Identical >= 32-char CSPRNG secret matching Backend Authentication__CentralFederation__SessionRelayHmacSecret
SCRIPE_SESSION_RELAY_HMAC_SECRET=<64_CHAR_HEX_CSPRNG_SECRET>
```

---

## 3. Exact Production Smoke-Check Commands (Post-Deploy Verification)

Run from any operator workstation with `curl` and `dig` immediately after DevOps applies the Cloudflare, Railway, and Vercel changes:

```bash
# ── 1. DNS Resolution Checks ─────────────────────────────────────────────────
dig +short A auth.scripe.org && dig +short CNAME auth.scripe.org
dig +short A admin.scripe.org && dig +short CNAME admin.scripe.org
dig +short A api.scripe.org

# ── 2. Direct-to-Origin Lockout vs. Cloudflare Health Probes ─────────────────
# Direct Railway hit to non-health endpoint MUST be rejected 403 (proves X-Scripe-Origin-Verify lockout)
curl -i -sS https://<RAILWAY_SERVICE_DOMAIN>.up.railway.app/.well-known/openid-configuration | head -n 15
# Expected: HTTP/2 403 {"error":"forbidden","message":"Origin verification required."}

# Public readiness probe through Cloudflare (and directly on Railway) MUST return 200 Healthy
# Expected: no `server: Kestrel`, no `set-cookie: __Host-XSRF-TOKEN`, `cache-control: no-store, no-cache`
curl -i -sS https://api.scripe.org/health/ready
curl -i -sS https://<RAILWAY_SERVICE_DOMAIN>.up.railway.app/health/ready

# Prometheus metrics endpoint MUST be gated behind PlatformAdminPolicy (401/403 when unauthenticated)
curl -i -sS https://api.scripe.org/metrics | head -n 10
# Expected: HTTP/2 401 or 403 (NEVER 200)

# ── 3. TLS, HSTS & ForwardedHeaders HTTPS Reconstruction (Verifies ID2083 Fixed) ─
curl -i -sS https://api.scripe.org/.well-known/openid-configuration | head -n 30
# Expected: HTTP/2 200 + strict-transport-security + "issuer":"https://api.scripe.org/"

curl -sS https://api.scripe.org/.well-known/jwks | head -c 300 && echo ""
# Expected: JSON Web Key Set {"keys":[...]}

curl -sS https://api.scripe.org/api/v1/auth/saml/metadata | grep -o 'entityID="[^"]*"'
# Expected: entityID="https://api.scripe.org/api/v1/auth/saml/metadata" (https://, NEVER http://)

# ── 4. Central Auth & Admin UI Hosts + App Security Headers ──────────────────
curl -i -sS https://auth.scripe.org/sso/continue | head -n 25
# Expected: HTTP/2 200 + strict-transport-security + CSP frame-ancestors 'none' + nonce-

curl -i -sS https://auth.scripe.org/login | head -n 25
curl -i -sS https://admin.scripe.org/login | head -n 25
# Expected: HTTP/2 200 + Content-Security-Policy + X-Frame-Options: DENY + X-Content-Type-Options: nosniff + Cross-Origin-Opener-Policy: same-origin-allow-popups + strict-transport-security

# ── 5. CORS Allowlist, Evil-Origin Rejection & Relay Header Non-Exposure ─────
# Trusted central auth origin -> 204 with Access-Control-Allow-Origin: https://auth.scripe.org
curl -i -sS -X OPTIONS https://api.scripe.org/api/v1/auth/sso/handoff \
  -H "Origin: https://auth.scripe.org" \
  -H "Access-Control-Request-Method: POST" \
  -H "Access-Control-Request-Headers: content-type"

# Untrusted origin -> NO Access-Control-Allow-Origin header
curl -i -sS -X OPTIONS https://api.scripe.org/api/v1/auth/sso/handoff \
  -H "Origin: https://evil.example.com" \
  -H "Access-Control-Request-Method: POST"

# Verify X-Scripe-Relay-Refresh-* is NEVER exposed in Access-Control-Expose-Headers
curl -sS -D - -o /dev/null -X OPTIONS https://api.scripe.org/api/v1/auth/sso/handoff \
  -H "Origin: https://auth.scripe.org" \
  -H "Access-Control-Request-Method: POST" | grep -i "access-control-expose-headers"

# ── 6. CSRF / Sec-Fetch-Site, OIDC Logout CSRF & BFF Micro-Relay Checks ──────
# Cross-site OIDC GET logout MUST be rejected 403 OIDC_LOGOUT_CSRF_BLOCKED (564000da8)
curl -i -sS "https://api.scripe.org/oidc/logout" \
  -H "Sec-Fetch-Site: cross-site" \
  -H "Sec-Fetch-Mode: no-cors" \
  -H "Sec-Fetch-Dest: image" \
  -H "Origin: https://evil.example.com" | head -n 15

# Handoff without Origin MUST fail closed 403 MISSING_CALLER_ORIGIN (ead632a6a)
curl -i -sS -X POST "https://api.scripe.org/api/v1/auth/sso/handoff" \
  -H "Content-Type: application/json" \
  -d '{"code":"probe","state":"probe"}' | head -n 15

# Run against https://auth.scripe.org (and each onboarded custom domain e.g. https://portal.club.com)
for HOST in "https://auth.scripe.org"; do
  echo "=== Relay & SSO Nonce Binding Checks: $HOST ==="
  # GET /api/auth/sso/bind -> 405 Method Not Allowed (Allow: POST); same-origin POST -> 200 + __Host-scripe_sso_nonce
  curl -i -sS "$HOST/api/auth/sso/bind" | head -n 10
  curl -i -sS -X POST "$HOST/api/auth/sso/bind" \
    -H "Origin: $HOST" \
    -H "Sec-Fetch-Site: same-origin" \
    -H "Content-Type: application/json" | head -n 15
  # GET /api/auth/session/establish -> 405 Method Not Allowed (Allow: POST)
  curl -i -sS "$HOST/api/auth/session/establish" | head -n 10
  # Invalid establish mode -> 400 invalid_establish_mode (f93fc3533)
  curl -i -sS -X POST "$HOST/api/auth/session/establish" \
    -H "Origin: $HOST" \
    -H "Sec-Fetch-Site: same-origin" \
    -H "Content-Type: application/json" \
    -d '{"mode":"invalid-mode"}' | head -n 10
  # Cross-site POST -> 403 cross_site_request_forbidden
  curl -i -sS -X POST "$HOST/api/auth/session/establish" \
    -H "Content-Type: application/json" \
    -H "Sec-Fetch-Site: cross-site" \
    -H "Origin: https://evil.example.com" \
    -d '{"code":"x","state":"y"}' | head -n 10
  # Missing Origin -> 403 missing_origin
  curl -i -sS -X POST "$HOST/api/auth/session/refresh" \
    -H "Content-Type: application/json" | head -n 10
  # Same-origin refresh without cookie -> 401 missing_refresh_session (or 503 ONLY if secret unset)
  curl -i -sS -X POST "$HOST/api/auth/session/refresh" \
    -H "Origin: $HOST" \
    -H "Sec-Fetch-Site: same-origin" \
    -H "Content-Type: application/json" | head -n 10
done

# ── 7. Rate-Limit Active Verification (Expect HTTP 429 + Retry-After) ────────
# Executes 11 rapid invalid login probes against LoginLimit=10/5m on a non-existent dummy identifier.
# Do NOT run against a real admin username (avoid triggering account lockout!).
for i in $(seq 1 11); do
  CODE=$(curl -s -o /dev/null -w "%{http_code}" -X POST https://api.scripe.org/api/v1/auth/admin/login \
    -H "Origin: https://admin.scripe.org" \
    -H "Sec-Fetch-Site: same-site" \
    -H "Sec-Fetch-Mode: cors" \
    -H "Content-Type: application/json" \
    -d '{"identifier":"smoke-probe-nonexistent@invalid.local","password":"invalid-probe-password"}')
  echo "Probe $i -> HTTP $CODE"
done
# Expected: Probes 1..10 -> 401; Probe 11 -> 429 (confirming ForwardedHeaders + RateLimiting active)
```

---

## 4. Handoff Alignment with `@fed-architect` & External IdP Rollout

Once DevOps clears Section 0.2 (`auth.scripe.org` DNS/Vercel, `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2`, `GeoIp__OriginVerificationSecret` Cloudflare Transform Rule, and Section 2 env vars) and Section 3 Smoke Checks pass:
1. Run `scripe db status -m Identity` and `scripe db update -m Identity` (verifying `AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage`, multi-DB verified in `9aedf12b9`).
2. Follow [`REAL_PROVIDER_INTEGRATION_RUNBOOK.md`](./REAL_PROVIDER_INTEGRATION_RUNBOOK.md) (owned by `@fed-architect`) to provision Google, Microsoft Entra ID (`email` + `xms_edov` optional claims), GitHub, and tenant Enterprise OIDC/SAML providers against `https://api.scripe.org/api/v1/auth/oidc/callback` and `https://api.scripe.org/api/v1/auth/saml/acs/{providerId}`.
