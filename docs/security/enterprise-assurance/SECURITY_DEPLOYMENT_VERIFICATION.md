# SCRIPE Security Deployment, HTTP Framing & Edge Verification Report

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Authors:** `sec-infra` (Slice I1 `118982aab` + Wave 1 Redis DataProtection `8968bee3b`) · `@sec-architect` (Wave 5 Consolidation) · Partnering with `@devops-release` & `@sec-browser`  
**Branch:** `feat/central-identity-federation`  
**Scope:** Area I & Wave 1–4 Deployment Readiness — HTTP Request Smuggling (`CL+TE`), Proxy Chain (`Cloudflare` -> `Railway` -> `Kestrel` -> `YARP`), Security Header Layering, Multi-Replica Encrypted Redis `IDataProtectionProvider` Key-Ring (`#257`), Fail-Closed C# Defaults (`ba2e85344`/`efcacddc8`), Domain & First-Party Custom-Domain BFF Cookie Parity, TLS / Origin Lockout, and Exact Post-Deploy Operator Verification Commands.  
**Related Docs:** [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md`](../central-identity-federation/DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) · [`JSENTINEL_PARSED_INDEX.md`](./JSENTINEL_PARSED_INDEX.md) · [`SECURITY_THREAT_MODEL.md`](./SECURITY_THREAT_MODEL.md) · [`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`](./JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md) · [`SECURITY_GO_NO_GO.md`](./SECURITY_GO_NO_GO.md)

---

## 1. Executive Summary & Live Read-Only Infrastructure Audit

Non-destructive, read-only `GET` verification executed against live endpoints on `2026-11-24T08:29–08:32Z` (paired with full codebase remediation across Phases S2–S3 and Waves 1–4) established:

1. **JSENTINEL `F09` (`CL+TE` framing) & `F43` (`Server: Vercel`) are External Managed-Edge Behaviors (`External infrastructure dependency with precise configuration and verification instructions`), NOT App Bugs:**
   - `scripe.admin.scripe.org` terminates at **Vercel Edge (`Server: Vercel`, `X-Vercel-Id`)**, which normalizes HTTP/1.1/HTTP/2 framing before invoking Next.js (`SCRIPE-Frontend/src/proxy.ts`); `next.config.ts:124` sets `poweredByHeader: false`.
   - Backend **.NET 10 Kestrel** natively enforces **RFC 9112 §6.3** (duplicate differing `Content-Length` -> `400 Bad Request`; `CL+TE` -> overrides `CL` with `TE: chunked`, strips `Content-Length`, and forces `Connection: close`) and suppresses `Server: Kestrel` via `options.AddServerHeader = false` (`118982aab`, `HostFramingAndSecurityHeadersTests` `7/7`, `BE-042`).
2. **Backend Multi-Replica Persistence & Fail-Closed Cloud-Clone Defaults Are Now CLOSED in Code (`8968bee3b`, `ba2e85344`, `efcacddc8`):**
   - **Multi-Replica Encrypted Redis `IDataProtectionProvider` (`#257` CLOSED — `8968bee3b`):** Prior single-replica constraint is eliminated. `AddScripeDataProtection` persists ASP.NET Core Data Protection keys (`OidcConsent.Ticket`, `OidcSession`, antiforgery) into Redis (`{Cache:InstanceName}dataprotection:keys`) or `DataProtection:KeyDirectory` encrypted via AES-256-GCM (HKDF-SHA256 derived from `DataProtection:EncryptionKey` or fallback `IdEncryption:Key`, zero-downtime key rotation via `DataProtection:PreviousEncryptionKeys`, `DtdProcessing.Prohibit` XXE defense, **fail-closed startup** outside Dev/Testing).
   - **Fail-Closed C# Defaults (`ba2e85344`, `efcacddc8`):** Because `SCRIPE-Backend/.gitignore:38` ignores `src/Host/API/appsettings.Production.json` on clean cloud git clones (Railway CI), safe defaults are now enforced directly in C# code: `IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `TenancySettings` (`PlatformDomain = "admin.scripe.org"`, `CnameTarget = "admin.scripe.org"`, `VerificationPrefix = "_scripe-verify"`, `TokenPrefix = "nxr_"`), `VerificationSettings` (`PasswordResetExpirationMinutes = 10`, `[Range(6, 10)]` on `CodeLength` with `.ValidateDataAnnotations().ValidateOnStart()` + runtime `OtpService` guard), and `CentralFederationOptions.EnableCentralNativeAndPasskeyMigration = false` (Decision 2).
3. **Live Production Edge Drift Remains Strictly External DevOps Cutover Scope:**
   - **Vercel (`scripe.admin.scripe.org` & `admin.scripe.org`):** Must deploy `SCRIPE-Frontend` (`>= 2f962e2a4`) to activate `F02, F10, F11, F28–F30` nonced CSP/headers and first-party BFF routes (`/api/auth/sso/{bind,consume-binding}`, 14-mode `/api/auth/session/establish`).
   - **Cloudflare DNS + Vercel (`auth.scripe.org`):** Currently `ENOTFOUND`; requires DNS `CNAME` + Vercel custom domain attachment.
   - **Railway (`api.scripe.org`):** Active live path is **Cloudflare -> Railway (`x-railway-edge: cdg1`)** (legacy Render `503` suspended). Must deploy `SCRIPE-Backend` (`>= ac5955af2`) and inject mandatory Railway edge & secret environment variables (§5.1) to clear live `ID2083` `400` on `/.well-known/openid-configuration` and enforce Cloudflare origin lockout.

---

## 2. Reconciliation of `JSENTINEL_PARSED_INDEX.md` (Area I & Header Layering — Exact 4 Dispositions)

| JSENTINEL ID | Claim / Target | Exact Canonical Disposition | Codebase & Verification Evidence |
|---|---|---|---|
| **F09 / PB04** | `Server accepts conflicting CL+TE framing headers` (`scripe.admin.scripe.org/`) | **External infrastructure dependency with precise configuration and verification instructions** | Vercel Edge terminates/normalizes framing before Next.js (`src/proxy.ts`). Backend `.NET 10` Kestrel strictly enforces RFC 9112 §6.3 (`HostFramingAndSecurityHeadersTests` `7/7` loopback `TcpClient` proof, `118982aab`). See §5.2 #4. |
| **F43** | `Server version banner disclosed` (`Vercel`) | **External infrastructure dependency with precise configuration and verification instructions** | `Server: Vercel` is set by Vercel Edge (`next.config.ts:124` sets `poweredByHeader: false`). Backend `HostConfiguration.cs` enforces `options.AddServerHeader = false` (`118982aab`, `BE-042`). See §5.2 #4. |
| **F46** | `WAF/CDN detected: Vercel` | **Informational with no actionable vulnerability** | Expected Grey-Cloud Vercel frontend + Orange-Cloud Cloudflare `api.scripe.org` (`CloudflareOriginVerificationMiddleware`, `feac50f72`). |
| **F02, F10, F11, F28, F29, F30** | Missing `CSP`, `XCTO`, `XFO`, `PP`, `RP`, `COOP` on live `scripe.admin.scripe.org/` | **Fixed and regression-tested** *(Prod activation requires Vercel/Railway cutover — §5.2 #2 & #4)* | Closed in `SCRIPE-Frontend` `ed2a07b3e`, `ed4c1e414`, `84be82539` & `SCRIPE-Backend` `118982aab`; live verified in `[S3-E2E-01]` (`d8ec386ad`, `0` non-`eval` CSP violations). |
| **EP43–EP45, EP66, EP68** | `/vary`, `/x-action-redirect`, `/x-action-revalidated`, `/X-Request-URL`, `/dpl` | **Proven false positive with concrete evidence** | Next.js / Vercel internal header & deployment token strings extracted from static JS chunks; not HTTP routes. |
| **EP69, EP70** | `/_next/image`, `/_next/static/immutable` | **Informational with no actionable vulnerability** | `next.config.ts:119-121` enables AVIF/WebP only without `dangerouslyAllowSVG` or wildcard `remotePatterns`. |

---

## 3. End-to-End Request Processing, Multi-Domain Cookie & Header Layering Matrix

| Hop / Layer | Frontend (`admin.scripe.org`, `*.admin.scripe.org`, `auth.scripe.org`, Verified Custom Domains) | Backend (`api.scripe.org`) |
|---|---|---|
| **1. DNS & Edge CDN** | Grey Cloud DNS (`CNAME -> vercel-dns-017.com` or customer `CNAME` + exact `_scripe-verify.<domain>` TXT) -> **Vercel Edge Network** (`HSTS: max-age=63072000`). | Orange Cloud **Cloudflare Edge** (TLS 1.2/1.3 Full Strict, HSTS `31536000; includeSubDomains; preload`, Cache Bypass on `api.scripe.org`), injecting `X-Scripe-Origin-Verify`. |
| **2. Hosting / LB Hop** | Vercel Edge normalizes HTTP/1.1/2 framing and sets `x-vercel-forwarded-for`, `x-forwarded-proto`. | **Railway Edge** (`x-railway-edge`) terminates TLS and forwards HTTP to rootless container `:8080` (`USER $APP_UID`, `8932ab86f`, `cc11ad9e5`). |
| **3. App Proxy / Runtime** | `Next.js 16.4.6` (`src/proxy.ts` + App Router). Single authoritative per-request 128-bit `x-nonce` CSP, `COOP: same-origin-allow-popups`, `XFO: DENY` (`SAMEORIGIN` strictly `/studio-preview` & `/dashboard-preview`), `no-store` on SSR + `307`, `poweredByHeader: false`. | **Kestrel (.NET 10)** enforces RFC 9112 §6.3, `AddServerHeader = false`, `MaxRequestBodySize = 55MB`, `MaxConcurrentConnections = 1000`, `RequestHeadersTimeout = 30s`, `MaxRequestHeaderCount = 100`, `MaxRequestHeadersTotalSize = 32KB`, `KeepAliveTimeout = 120s`, `365d` HSTS, `X-XSS-Protection: 0`, `COOP: same-origin`, scoped SAML POST CSP. |
| **4. Host, IP, Session & DataProtection** | First-party BFF `/api/auth/sso/{bind,consume-binding}` (`__Host-scripe_sso_nonce`) and `/api/auth/session/{establish,refresh,logout}` (`14` allowlisted establish modes, `0` third-party cookies, 64-hex HMAC-SHA256 `timingSafeEqual`, `Host`-over-`X-Forwarded-Host`, Sudo header forwarding). | `HostFilteringMiddleware` (`AllowedHosts` fail-closed), `ForwardedHeaders` (`XForwardedFor \| XForwardedProto` only, `ForwardLimit=2`), `GET /api/v1/auth/oidc/start` `__Host-scripe_oidc_tx` (`FED-TX-01`), `CloudflareOriginVerificationMiddleware` (`403` on missing/invalid `X-Scripe-Origin-Verify`), **multi-replica AES-256-GCM Redis `IDataProtectionProvider` (`{Cache:InstanceName}dataprotection:keys`, `8968bee3b`)**. |
| **5. Cache & Ops Endpoints** | Dynamic SSR & `404` responses emit `Cache-Control: private, no-cache, no-store, max-age=0, must-revalidate` (not vulnerable to Web Cache Deception); static-only `scripe-v3-static-only` `/sw.js`. | `CacheHeadersMiddleware` enforces `no-store, no-cache` + `Pragma: no-cache` across `GET`/`POST` `/api/*`, `/connect/*`, `/oidc/*`, `/plugin-api/*`; `PlatformHealthController` `NoStore = true`; `/hangfire` post-`UseAuthorization()`; `/metrics` `PlatformAdminPolicy`. |

---

## 4. Live Read-Only Production Probe Snapshot (`2026-11-24T08:29–08:32Z` Pre-Cutover Baseline)

| Target URL (Read-Only `GET`) | Observed Pre-Cutover Status | Observed Key Headers / Body | Required External Cutover Action |
|---|---|---|---|
| `https://scripe.admin.scripe.org/login` & `https://admin.scripe.org/login` | `200 OK` | `Server: Vercel`, `Cache-Control: private, no-store`, `HSTS`, **missing `CSP`/`XFO`/`XCTO`/`RP`/`PP`/`COOP`** | Deploy `SCRIPE-Frontend` (`>= 2f962e2a4`) to Vercel. |
| `https://scripe.admin.scripe.org/nonexistent-wcd-check.css` | `404 Not Found` | `Cache-Control: private, no-store`, `X-Vercel-Cache: MISS` | Verified safe against Web Cache Deception. |
| `https://auth.scripe.org/` | DNS `ENOTFOUND` | — | Create Cloudflare DNS `CNAME` + Vercel custom domain (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md`). |
| `https://api.scripe.org/health/ready` | `200 OK` | `Server: cloudflare`, `x-railway-edge: cdg1`, `Set-Cookie: __Host-XSRF-TOKEN` (pre-P1 build) | Deploy `SCRIPE-Backend` (`>= ac5955af2`) to Railway (clears XSRF on `/health*` + enforces `AddServerHeader = false`). |
| `https://api.scripe.org/.well-known/openid-configuration` | `400 Bad Request` | OpenIddict `ID2083` (`http://` scheme seen behind proxy) | Configure `ForwardedHeaders__KnownNetworks__0` + `ForwardedHeaders__ForwardLimit=2` on Railway. |
| `https://scripe-backend.onrender.com/health/ready` | `503 Service Unavailable` | `x-render-routing: suspend-by-user` | Legacy Render service suspended; Railway is active origin. |

---

## 5. Production Environment Configuration & Post-Deploy Operator Verification

### 5.1 Mandatory Railway & Vercel Production Environment Variables
Because `SCRIPE-Backend/.gitignore:38` excludes `src/Host/API/appsettings.Production.json` from fresh cloud git clones, Railway MUST inject these edge & secret variables (fail-closed C# defaults already guarantee `IdEncryptionOptions.AllowLegacyPlaintextStringFallback = false`, `TenancySettings` `_scripe-verify`/`nxr_`/`admin.scripe.org`, `VerificationSettings.PasswordResetExpirationMinutes = 10`, and `EnableCentralNativeAndPasskeyMigration = false`):

- **Railway Backend (`api.scripe.org` — multi-replica & restart-safe via `8968bee3b`):**
  - `ForwardedHeaders__KnownNetworks__0=<RAILWAY_EDGE_INTERNAL_CIDR>` and `ForwardedHeaders__ForwardLimit=2`
  - `GeoIp__OriginVerificationSecret=<32+-char-cloudflare-origin-secret>`
  - `IdEncryption__Key=<32+-char-secret>` (also serves as fallback root for `DataProtection` HKDF if `DataProtection__EncryptionKey` is omitted)
  - `DataProtection__EncryptionKey=<optional-dedicated-32+-char-secret>` & `DataProtection__PreviousEncryptionKeys__0=<rotated-prior-key>` (zero-downtime key rotation)
  - `Cache__Mode=Redis` & `Cache__ConnectionString=<redis-tls-uri>` (persists encrypted DataProtection XML keys in `{Cache:InstanceName}dataprotection:keys`)
  - `Verification__VerifierKey=<32+-char-hmac-secret>` (optional `Verification__CodeLength=7` for strict L2/L3 assessments; validated `6..10` at startup)
  - `Authentication__CentralFederation__SessionRelayHmacSecret=<32+-char-hmac-secret>` (paired identically with Vercel `SCRIPE_SESSION_RELAY_HMAC_SECRET`)
  - `WebAuthn__RpId=admin.scripe.org`, `WebAuthn__UserVerification=required`, and `Authentication__CentralFederation__EnableCentralNativeAndPasskeyMigration=false` (Decision 2 lock)
- **Vercel Frontend (`admin.scripe.org`, `*.admin.scripe.org`, `auth.scripe.org`, verified custom domains):**
  - `SCRIPE_SESSION_RELAY_HMAC_SECRET=<exact-paired-secret>`, `SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api`, `NEXT_PUBLIC_ENABLE_VERCEL_ANALYTICS=false`, `NEXT_PUBLIC_ENABLE_DEVTOOLS=false`.

### 5.2 Exact Post-Deploy Operator Verification Commands
Execute immediately after Vercel + Railway + Cloudflare cutover:
1. **Discovery, SAML & Origin Lockout (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md` §3):**
   - `curl -fsS https://api.scripe.org/.well-known/openid-configuration | grep '"issuer":"https://api.scripe.org/"'` -> `200 OK` with HTTPS URLs (eliminates `ID2083`).
   - `curl -sI https://auth.scripe.org/login` -> `200 OK` (resolves `ENOTFOUND`).
   - Direct origin probe (bypassing Cloudflare without `X-Scripe-Origin-Verify`) -> `403 Forbidden`.
   - Burst probe `/api/v1/auth/passkeys/authentication/begin` -> `429 Too Many Requests` (verifies `F18` live).
2. **Frontend Edge Headers & Nonce CSP (`F02, F10, F11, F28–F30`):**
   - `curl -sI https://admin.scripe.org/login` and `https://scripe.admin.scripe.org/login` -> confirm `Content-Security-Policy` (`script-src 'self' 'nonce-...'`, no `'unsafe-inline'`), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy`, `Cross-Origin-Opener-Policy: same-origin-allow-popups`, `Strict-Transport-Security`, and `Cache-Control: private, no-cache, no-store`.
   - `curl -sI https://admin.scripe.org/studio-preview` -> confirm `X-Frame-Options: SAMEORIGIN` and `frame-ancestors 'self'`.
3. **First-Party SSO Binding & `/oidc/start` TX Cookie (`ASVS 5.0.0 V10.2.2`):**
   - `curl -sI -X POST -H "Origin: https://admin.scripe.org" -H "Sec-Fetch-Site: same-origin" https://admin.scripe.org/api/auth/sso/bind` -> `200 OK`, `Set-Cookie: __Host-scripe_sso_nonce=...; HttpOnly; Secure; SameSite=Lax; Path=/` (no `Domain=`), `Cache-Control: no-store`.
   - `curl -sI "https://api.scripe.org/api/v1/auth/oidc/start?providerId=<id>&browserBindingHash=<43-char-hash>"` -> `302` with `Set-Cookie: __Host-scripe_oidc_tx=...; HttpOnly; Secure; SameSite=Lax; Path=/` (never plain `scripe_oidc_tx` in Production).
4. **Backend Host Hardening, Metrics & Multi-Replica DataProtection (`F09, F43, TH-INFRA-01, #257`):**
   - `curl -sI https://api.scripe.org/metrics` (unauthenticated) -> `401`/`403` (never `200`).
   - `curl -sI https://api.scripe.org/health/ready` -> `200 OK`, zero `Server: Kestrel`, zero `Set-Cookie: __Host-XSRF-TOKEN`, `X-XSS-Protection: 0`, `Cross-Origin-Opener-Policy: same-origin`, zero duplicate headers.
   - Verify Redis key `SCRIPE:dataprotection:keys` contains encrypted XML (`<value version="1" alg="A256GCM">`) and zero plaintext key material across multi-replica restart.
