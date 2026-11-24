# SCRIPE Security Deployment, HTTP Framing & Edge Verification Report

**Owner:** `sec-infra` (Infrastructure, HTTP Framing & Deployment Security Engineer) · Partnering with `@devops-release` & `@sec-browser`  
**Branch:** `feat/central-identity-federation`  
**Scope:** Area I — HTTP Request Smuggling (`CL+TE`), Proxy Chain (`Cloudflare` -> `Railway`/`Render` -> `Kestrel` -> `YARP`), Security Header Layering, Cache Poisoning / Web Cache Deception, TLS / Origin Lockout, and Live Read-Only Production Header Verification.  
**Related Docs:** [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md`](../central-identity-federation/DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md) · [`JSENTINEL_PARSED_INDEX.md`](./JSENTINEL_PARSED_INDEX.md) · [`SECURITY_THREAT_MODEL.md`](./SECURITY_THREAT_MODEL.md) · [`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`](./JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md)

---

## 1. Executive Summary & Live Read-Only Infrastructure Audit

Non-destructive, read-only `GET` verification executed against live endpoints on `2026-11-24T08:29–08:32Z` (paired with codebase inspection across `SCRIPE-Backend` and `SCRIPE-Frontend`) established:

1. **JSENTINEL `F09` (`Server accepts conflicting CL+TE framing headers` on `https://scripe.admin.scripe.org/`) is Managed-Edge Normalization (Vercel Edge), NOT a Next.js or Kestrel Parser Differential.**
   - `scripe.admin.scripe.org` terminates at **Vercel Edge (`Server: Vercel`, `X-Vercel-Id`)**, which normalizes HTTP/1.1/HTTP/2 framing before invoking Next.js (`SCRIPE-Frontend/src/proxy.ts`). Next.js application code never parses raw TCP framing or `Transfer-Encoding`.
   - On the backend, **.NET 10 Kestrel** natively enforces **RFC 9112 §6.3**: rejects duplicate differing `Content-Length` headers with `HTTP/1.1 400 Bad Request`, and when both `Content-Length` and `Transfer-Encoding: chunked` arrive together, overrides `Content-Length` with `Transfer-Encoding: chunked`, strips `Content-Length` from `HttpRequest.Headers`, and forces `Connection: close` to eliminate HTTP/1.1 keep-alive smuggling desync (proven via live loopback Kestrel `TcpClient` test in `HostFramingAndSecurityHeadersTests.cs`).
2. **Two Live Production Drift Conditions Identified (External Deployment / Ops Action Required):**
   - **Frontend Drift (`scripe.admin.scripe.org` & `admin.scripe.org`):** Live Vercel (`Last-Modified: Sun, 22 Nov 2026 23:58:19 GMT`) serves a pre-`f01c42d57` build lacking `Content-Security-Policy`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`, and `Cross-Origin-Opener-Policy`. Additionally, `auth.scripe.org` returns `NXDOMAIN`/`ENOTFOUND`.
   - **Backend Host Drift (`api.scripe.org`):** Live `https://api.scripe.org/health/ready` (`200 OK`) routes via **Cloudflare -> Railway** (`Server: cloudflare`, `x-railway-edge: cdg1`, `x-railway-request-id`, `x-hikari-trace`), whereas legacy `https://scripe-backend.onrender.com/health/ready` returns `503` (`x-render-routing: suspend-by-user`). Live `https://api.scripe.org/.well-known/openid-configuration` still returns **`400 Bad Request`** (OpenIddict `ID2083`) because the deployed Railway instance lacks `ForwardedHeaders__KnownNetworks__0` + `ForwardedHeaders__ForwardLimit=2` (now reconciled in `DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md` commit `b2ab95ac1`).
3. **Backend Host & Pipeline Hardening Implemented (Slice I1):**
   - Suppressed `Server: Kestrel` banner (`AddServerHeader = false`) and locked explicit Kestrel bounds in `HostConfiguration.cs`.
   - Replaced `Headers.Append` with indexer assignment, set `X-XSS-Protection: 0`, added `Cross-Origin-Opener-Policy: same-origin`, configured 365-day HSTS with `IncludeSubDomains`, and added endpoint-scoped CSP compatibility for ITfoxtec `Saml2PostBinding` auto-submit HTML responses in `SecurityConfiguration.cs`.
   - Moved Hangfire dashboard/recurring job registration post-`UseAuthorization()` and gated `/metrics` behind `.RequireAuthorization("PlatformAdminPolicy")` in `MiddlewarePipeline.cs`.
   - Hardened `PlatformHealthController.GetHealth` to `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]`.

---

## 2. Reconciliation of `JSENTINEL_PARSED_INDEX.md` (Area I & Header Layering)

| JSENTINEL ID | Claim / Target | Disposition | Codebase & Live Verification Evidence |
|---|---|---|---|
| **F09 / PB04** | `Server accepts conflicting CL+TE framing headers` (`POST` `CL:6 + TE:chunked -> 200`, `scripe.admin.scripe.org/`) | **Managed-Edge Behavior (No App Patch)** | `scripe.admin.scripe.org` runs behind `Server: Vercel`. Vercel's managed edge terminates HTTP/1.1/2 framing before Next.js (`next.config.ts`, `src/proxy.ts`). Backend Kestrel .NET 10 strictly enforces RFC 9112 §6.3 (overrides `CL` with `TE:chunked`, strips `Content-Length`, and forces `Connection: close`; rejects duplicate differing `CL` with `400`, verified via `TcpClient` loopback test). |
| **F43** | `Server version banner disclosed` (`Vercel` on `scripe.admin.scripe.org/`) | **Managed-Edge (FE) + Fixed on BE** | `Server: Vercel` is set by Vercel Edge (`next.config.ts:124` sets `poweredByHeader: false`). On Backend, `HostConfiguration.ConfigureKestrelOptions` now sets `options.AddServerHeader = false` to suppress `Server: Kestrel`. |
| **F46** | `WAF/CDN detected: Vercel` | **Informational / Expected** | Matches Grey-Cloud DNS -> Vercel frontend topology; Backend `api.scripe.org` sits behind Orange-Cloud Cloudflare + `CloudflareOriginVerificationMiddleware.cs` (`X-Scripe-Origin-Verify`). |
| **F02, F10, F11, F28, F29, F30** *(co: `sec-browser`)* | Missing `CSP`, `X-Content-Type-Options`, `X-Frame-Options`, `Permissions-Policy`, `Referrer-Policy`, `COOP` on `scripe.admin.scripe.org/` | **Deployment Drift + Code Gap Closed** | Confirmed missing live (`2026-11-24T08:29:45Z`) because `f01c42d57` was not yet deployed to Vercel; `@sec-browser` closes `COOP`, HSTS, nonce CSP, and Studio iframe `SAMEORIGIN` scoping in `src/proxy.ts` + `next.config.ts`, while `SecurityConfiguration.cs` closes backend `COOP`, `X-XSS-Protection: 0`, 365d HSTS, and indexer headers. |
| **EP43–EP45, EP66, EP68** | `/vary`, `/x-action-redirect`, `/x-action-revalidated`, `/X-Request-URL`, `/dpl` | **False Endpoints (Static JS Noise)** | Next.js / Vercel internal header and deployment token literals extracted via JS regex from `_next/static/immutable/chunks/*.js`. Not HTTP routes. |
| **EP69, EP70** | `/_next/image`, `/_next/static/immutable` | **Standard Next.js Asset Routes** | `next.config.ts:119-121` enables AVIF/WebP only without `dangerouslyAllowSVG` or wildcard `remotePatterns`. Static chunks carry immutable `Cache-Control: public,max-age=31536000,immutable`. |

---

## 3. End-to-End Request Processing & Header Layering Matrix

| Hop / Layer | Frontend (`admin.scripe.org`, `*.admin.scripe.org`, `auth.scripe.org`, custom domains) | Backend (`api.scripe.org`) |
|---|---|---|
| **1. DNS & Edge CDN** | Grey Cloud DNS (`CNAME -> vercel-dns-017.com`, or customer `CNAME` + `TXT`) -> **Vercel Edge Network** (`Server: Vercel`, `Strict-Transport-Security: max-age=63072000`). | Orange Cloud **Cloudflare Edge** (`Server: cloudflare`, `CF-RAY`, TLS 1.2/1.3 Full Strict, HSTS `31536000; includeSubDomains; preload`, Cache Bypass on `api.scripe.org`). Injects `X-Scripe-Origin-Verify`. |
| **2. Hosting / LB Hop** | Vercel Edge normalizes HTTP/1.1/2 framing and sets `x-vercel-forwarded-for`, `x-forwarded-proto`. | **Railway Edge** (`x-railway-edge: cdg1`, `x-railway-request-id`) or **Render LB** terminates TLS and forwards HTTP to container `:8080`. |
| **3. App Proxy / Runtime** | `Next.js 16.4.6` (`src/proxy.ts` + App Router). `next.config.ts` sets `poweredByHeader: false`; `src/proxy.ts` owns single authoritative dynamic `CSP` (`x-nonce`), `COOP`, `XFO`/`frame-ancestors`, and `no-store` (`next.config.ts` covers `/offline.html` + `/api/:path*`). | **Kestrel (.NET 10)** enforces RFC 9112 §6.3, `AddServerHeader = false`, `MaxRequestBodySize = 55MB`, `MaxConcurrentConnections = 1000`, `RequestHeadersTimeout = 30s`, `MaxRequestHeaderCount = 100`, `MaxRequestHeadersTotalSize = 32KB`, `KeepAliveTimeout = 120s`. |
| **4. Host & IP Trust** | BFF relay (`session-relay-hmac.ts:75-129`) resolves IP via `cf-connecting-ip` -> `x-vercel-forwarded-for` -> `x-real-ip` -> rightmost non-private `x-forwarded-for`, and validates `Origin == authorityOrigin`. | `HostFilteringMiddleware` enforces `AllowedHosts` (fail-closed if `"*"` outside Dev/Testing via `CentralFederationSecretValidator.cs:54`). `ForwardedHeadersConfiguration.cs:123-181` processes ONLY `XForwardedFor \| XForwardedProto` (never `XForwardedHost`), failing closed via `IPAddress.None` sentinel when unconfigured. |
| **5. Origin Lock & Internal Mesh** | Direct SSR/API BFF calls route through `SCRIPE_API_INTERNAL_URL=https://api.scripe.org/api` (transiting Cloudflare). | `CloudflareOriginVerificationMiddleware.cs` rejects non-health requests lacking fixed-time-verified `X-Scripe-Origin-Verify` with `403`. `GatewayConfiguration.cs` (YARP) activates ONLY when `Architecture:Mode == "Microservice"` and `MODULE_NAME == "Gateway"`. |
| **6. Cache & ETag Layering** | Dynamic SSR & 404 responses emit `Cache-Control: private, no-cache, no-store, max-age=0, must-revalidate` (verified live on `/login` and `/nonexistent-wcd-check.css`). BFF `/api/auth/session/*` routes emit `private, no-store, no-cache, max-age=0` + `Vary: Origin, Sec-Fetch-Site`. | `CacheHeadersMiddleware.cs` enforces `no-store, no-cache` + `Pragma: no-cache` across `/api/*`, `/connect/*`, `/oidc/*` (`GET` & `POST`, per Slice S1); `PlatformHealthController` sets `NoStore = true`; `ETagMiddleware` skips `>5MB`, SSE, and `Content-Disposition` downloads. |

---

## 4. Live Read-Only Production Probe Snapshot (`2026-11-24T08:29–08:32Z`)

| Target URL (Read-Only `GET`) | Observed Status | Observed Key Headers / Body | Assessment |
|---|---|---|---|
| `https://scripe.admin.scripe.org/` | `307 Temporary Redirect` | `Location: /login?redirect=%2F`, `Server: Vercel`, `Cache-Control: public, max-age=0, must-revalidate`, `HSTS: max-age=63072000` | Pre-`f01c42d57` deployment lacks security headers on redirect. |
| `https://scripe.admin.scripe.org/login` | `200 OK` | `Server: Vercel`, `Cache-Control: private, no-cache, no-store, max-age=0, must-revalidate`, `HSTS: max-age=63072000`, **missing `CSP`/`XFO`/`XCTO`/`RP`/`PP`/`COOP`** | Deployment drift: Vercel production must redeploy `feat/central-identity-federation`. |
| `https://admin.scripe.org/login` | `200 OK` | Identical to `scripe.admin.scripe.org/login` | Same Vercel deployment drift. |
| `https://scripe.admin.scripe.org/nonexistent-wcd-check.css` | `404 Not Found` | `Cache-Control: private, no-cache, no-store, max-age=0, must-revalidate`, `X-Vercel-Cache: MISS` | **Not vulnerable to Web Cache Deception** (SSR/404s not cached at Vercel edge). |
| `https://auth.scripe.org/` | DNS `ENOTFOUND` | — | Open DevOps blocker (`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md` §0.2 #1). |
| `https://api.scripe.org/health/ready` | `200 OK` | `Server: cloudflare`, `x-railway-edge: cdg1`, `Cache-Control: no-store, no-cache`, `x-content-type-options: nosniff`, `x-frame-options: DENY`, `etag: W/"..."`, `Set-Cookie: __Host-XSRF-TOKEN=...` | Confirms Cloudflare -> Railway live path; pre-hardening build still emits XSRF cookie on `/health/ready` (`@be-policy` Slice P1 closes). |
| `https://api.scripe.org/.well-known/openid-configuration` | `400 Bad Request` | `Server: cloudflare`, `x-railway-edge: cdg1`, `content-type: application/json;charset=UTF-8` | OpenIddict `ID2083`: Railway proxy `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2` not yet configured in live env. |
| `https://scripe-backend.onrender.com/health/ready` | `503 Service Unavailable` | `x-render-routing: suspend-by-user` | Legacy Render service suspended; Railway is active live origin. |

---

## 5. Slice I1 Backend Changes & Verification Commands

### 5.1 Modified & Added Files (`SCRIPE-Backend`)
- `src/Host/API/Extensions/HostConfiguration.cs`: Extracted `ConfigureKestrelOptions` setting `options.AddServerHeader = false`, explicit header/line/keepalive limits (`MaxRequestHeaderCount = 100`, `MaxRequestHeadersTotalSize = 32KB`, `MaxRequestLineSize = 8KB`, `KeepAliveTimeout = 120s`, `RequestHeadersTimeout = 30s`, `MaxRequestBodySize = 55MB`, `MaxConcurrentConnections = 1000`), and wired `builder.Services.AddSecurityConfiguration()`.
- `src/Host/API/Extensions/SecurityConfiguration.cs`: Added `AddSecurityConfiguration` (`365d` HSTS with `IncludeSubDomains`), replaced `Headers.Append` with indexer assignment (`ApplyDefaultSecurityHeaders`), set `X-XSS-Protection: 0`, added `Cross-Origin-Opener-Policy: same-origin`, and added `OnStarting` SAML IdP POST-binding HTML detection (`IsSamlPostBindingHtmlResponse` / `BuildSamlPostBindingCsp`) so ITfoxtec `Saml2PostBinding` auto-submit forms to registered external HTTPS SP ACS URLs are permitted without weakening global API CSP.
- `src/Host/API/Extensions/MiddlewarePipeline.cs`: Moved `UseBackgroundJobsConfiguration` and `RegisterRecurringJobs` after `UseAuthorization()` so `HangfireDashboardAuthorizationFilter` receives populated authenticated `HttpContext.User` claims; gated `/metrics` (`MapPrometheusScrapingEndpoint("/metrics").RequireAuthorization("PlatformAdminPolicy")`).
- `src/Host/API/Controllers/System/PlatformHealthController.cs`: Replaced `[ResponseCache(Duration = 10, VaryByHeader = "Authorization")]` with `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]`.
- `tests/API.UnitTests/Security/HostFramingAndSecurityHeadersTests.cs`: Unit + live loopback Kestrel `TcpClient` RFC 9112 (`CL+TE` `Connection: close` + duplicate `CL` `400`) and header-layering verification suite (`7/7` passing).

### 5.2 Operator Verification Checklist (Post-Deploy Smoke Checks)
After deploying the hardened backend & frontend builds and configuring Railway `ForwardedHeaders__KnownNetworks__0` + `ForwardLimit=2`, `GeoIp__OriginVerificationSecret`, and `auth.scripe.org` DNS/Vercel domain:
1. Run all smoke checks in [`DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md` §3](../central-identity-federation/DEVOPS_CLOUDFLARE_PRODUCTION_HANDOFF_BLUEPRINT.md#3-exact-production-smoke-check-commands-post-deploy-verification) (`openid-configuration -> 200`, `saml/metadata -> https://`, `auth.scripe.org -> 200`, direct origin non-health -> `403`, rate-limit `429`).
2. Confirm `curl -sI https://admin.scripe.org/login` returns `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, `Cross-Origin-Opener-Policy`, and `Strict-Transport-Security`.
3. Confirm `curl -sI https://api.scripe.org/metrics` without PlatformAdmin JWT returns `401`/`403` (never `200`).
4. Confirm `curl -sI https://api.scripe.org/health/ready` returns `200` without `Server: Kestrel` or duplicate security headers.
