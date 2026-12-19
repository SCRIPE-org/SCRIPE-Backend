# SCRIPE Browser Security Headers, Client XSS & Cross-Origin Messaging Policy

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document Path:** `SCRIPE-Backend/docs/security/enterprise-assurance/SECURITY_HEADERS_AND_BROWSER_POLICY.md`  
**Owner:** Browser Security Engineer (`@sec-browser`) — Security Assurance & Hardening Department  
**Branch:** `feat/central-identity-federation`  
**Frontend Baseline Commits:** `ed2a07b3e`, `ed4c1e414`, `7b4547616`, `c036eb63e`, `84be82539` (`SCRIPE-Frontend`)  
**Related Assurance Docs:** [`SECURITY_DEPLOYMENT_VERIFICATION.md`](./SECURITY_DEPLOYMENT_VERIFICATION.md) · [`SECURITY_CI_GATES_REPORT.md`](./SECURITY_CI_GATES_REPORT.md) · [`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`](./JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md) · [`SECURITY_THREAT_MODEL.md`](./SECURITY_THREAT_MODEL.md)

---

## 1. Platform Topology & Defense Boundaries

This policy governs browser execution security across all SCRIPE web origins: `admin.scripe.org`, `*.admin.scripe.org`, `auth.scripe.org`, verified tenant custom domains, Customization Studio previews, and local development/CI runtimes (`Next.js 16.4.6` / `React 19.3.1`). Edge framing, Cloudflare origin verification, and `.NET 10` Kestrel header layering are documented in [`SECURITY_DEPLOYMENT_VERIFICATION.md`](./SECURITY_DEPLOYMENT_VERIFICATION.md).

**Live Production Deployment Note:** As captured in `SECURITY_DEPLOYMENT_VERIFICATION.md` (§1 & §4), live `scripe.admin.scripe.org` and `admin.scripe.org` still served an older Vercel deployment lacking these headers prior to promotion of `feat/central-identity-federation`. Deploying `SCRIPE-Frontend` at commit `84be82539` or newer resolves all live frontend header drift (`F02`, `F10`, `F11`, `F28`–`F30`).

---

## 2. Area A — Browser Security Headers & Per-Request Nonce CSP (`TH-WEB-01`)

Implemented in `SCRIPE-Frontend/src/core/config/security-headers.ts` (`242L`), `SCRIPE-Frontend/src/proxy.ts` (`108L`), `SCRIPE-Frontend/next.config.ts` (`123L`), and `SCRIPE-Frontend/src/app/layout.tsx` (`ed2a07b3e`, `ed4c1e414`, `84be82539`).

### 2.1 Single Authoritative CSP & Nonce Propagation Architecture

1. **No Dual-CSP Header Intersection:** Page routes receive **exactly one** `Content-Security-Policy` header from `src/proxy.ts` (`applyPageSecurityHeaders`). `next.config.ts` emits non-CSP baseline security headers on matched pages and reserves static `Content-Security-Policy` headers strictly for `/offline.html` and `/api/(.*)`, which bypass `src/proxy.ts`.
2. **128-Bit Per-Request Nonce Flow:**
   - `generateCspNonce()` draws `16` random bytes via `crypto.getRandomValues` and base64-encodes them per request in `src/proxy.ts`.
   - `src/proxy.ts` sets both `x-nonce` and `Content-Security-Policy` on forwarded `NextResponse.next({ request: { headers } })` request headers so Next.js 16 App Router attaches the nonce to framework hydration scripts automatically.
   - `RootLayout` (`src/app/layout.tsx`) reads `await headers()` (`headerList.get("x-nonce")`), applies `nonce={nonce}` to the static `#scripe-pre-paint` script, and forwards `nonce` through `<AppProvider initialLanguage={language} nonce={nonce}>` (`src/core/providers/app-provider.tsx`) to `next-themes` (`<ThemeProvider>`).
3. **Strict Script Policy Without `'unsafe-inline'` or `'strict-dynamic'`:** `buildPageCsp` sets `script-src 'self' 'nonce-${nonce}'` (appending `https://va.vercel-scripts.com` only when `NEXT_PUBLIC_ENABLE_VERCEL_ANALYTICS === "true"`, and `'unsafe-eval'` strictly when `isDev === true`). Omitting `'strict-dynamic'` preserves static `'self'` module chunks while rejecting any injected inline `<script>` or attribute handler missing the request nonce.

### 2.2 Complete Header & CSP Matrix

| Control / Header | Authoritative Value & Scope | Operational / Feature Justification |
|---|---|---|
| **Page CSP (`src/proxy.ts`)** | `default-src 'self'`; `script-src 'self' 'nonce-<b64>' [+telemetry] [+dev eval]`; `style-src 'self' 'unsafe-inline' https://fonts.googleapis.com`; `font-src 'self' data: https://fonts.gstatic.com`; `img-src 'self' data: blob: https: <apiOrigins>`; `media-src 'self' blob: https: <apiOrigins>`; `connect-src 'self' <apiOrigins> <wsOrigins> [+telemetry]`; `frame-src 'self' https: <apiOrigins>`; `frame-ancestors 'none'` (or `'self'` on previews); `object-src 'none'`; `base-uri 'self'`; `form-action 'self' <apiOrigins>`; `worker-src 'self'`; `manifest-src 'self'`; `upgrade-insecure-requests` (`!isDev && isHttps`) | Supports SignalR WebSockets (`wsOrigins`), tenant branding fonts/media, OIDC/SAML form posts (`form-action`), WebAuthn, and local HTTP `next start` E2E (`isHttps` gated on `x-forwarded-proto`/`request.nextUrl.protocol`). |
| **Static `/offline.html` CSP (`next.config.ts`)** | `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'none'` | Zero inline scripts: `public/offline.html` delegates behavior to static `public/offline.js` (`52L`, zero `innerHTML`). |
| **BFF `/api/(.*)` CSP (`next.config.ts`)** | `default-src 'none'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'none'` | Prevents browsers from executing/framing JSON/BFF API payloads. |
| **Clickjacking (`X-Frame-Options` & `frame-ancestors`)** | `SAMEORIGIN` + `frame-ancestors 'self'` strictly for `isFrameablePreviewPath(pathname)` (`/studio-preview`, `/dashboard-preview` and `/*` subpaths); `DENY` + `frame-ancestors 'none'` everywhere else. `next.config.ts` non-preview rule uses `"/((?!studio-preview(?:/\|$)|dashboard-preview(?:/\|$)).*)"`. | Protects auth, admin, and tenant screens against clickjacking while keeping Customization Studio same-origin iframes operational. |
| **`COOP` & `CORP`** | `Cross-Origin-Opener-Policy: same-origin-allow-popups` on pages; `Cross-Origin-Resource-Policy: same-origin` on `/api/(.*)`, `cross-origin` on `/(fonts\|brand)/:path*` & `/_next/static/:path*` | `same-origin-allow-popups` preserves third-party OAuth/SSO popup opener flows while isolating top-level browsing context; `CORP` shares static assets across verified custom domains while locking API BFF routes. |
| **`Permissions-Policy`** | `camera=(self), microphone=(), geolocation=(), publickey-credentials-get=(self), publickey-credentials-create=(self)` | Preserves WebAuthn/Passkeys & first-party camera flows; deprecated `interest-cohort=()` removed (`ed4c1e414`). |
| **`X-Content-Type-Options` & `Referrer-Policy`** | `nosniff`, `strict-origin-when-cross-origin`, `X-DNS-Prefetch-Control: off` | Emitted via `buildCommonSecurityHeaders` on both `next.config.ts` and `src/proxy.ts` `307` redirects. |
| **HSTS & SSR Caching** | `Strict-Transport-Security: max-age=31536000; includeSubDomains` (`!isDev`); `Cache-Control: private, no-store, no-cache, max-age=0, must-revalidate` + `Pragma: no-cache` on all SSR responses including `307` login redirects | Prevents edge/shared cache storage of authenticated/redirected HTML and enforces HTTPS in production. |
| **Trusted Types (Report-Only)** | `Content-Security-Policy-Report-Only: require-trusted-types-for 'script'; trusted-types default dompurify nextjs#bundler nextjs` | Collects DOM sink telemetry (`DOMPurify` + Next.js policies) prior to future enforcing mode rollout. |
| **Runtime & Asset Hygiene** | `productionBrowserSourceMaps: false`, `poweredByHeader: false`; `public/theme-noflash.js` (`20L`) on `global-error.tsx`; `app-provider.tsx` client `useEffect` `/sw.js` registration; self-hosted `/fonts/open-dyslexic/OpenDyslexic-{Regular,Bold}.woff` in `buildA11yTypographyCss.ts`; `<TelemetryGate />` mounted in `layout.tsx` | Eliminates third-party CDN font fetches, inline error/SW scripts, and source-map exposure. |

---

## 3. Area B — XSS, CSS, SVG, URI & CSV Hardening (`TH-WEB-02`)

Implemented across `27` files in `7b4547616` plus surgical sanitizer hardening in `84be82539`:

1. **Control-Char-Resistant URI & CSS Sanitization (`src/core/common/sanitize-css.ts`, `260L`; `src/core/common/sanitize.ts`, `142L`):**
   - `stripAsciiControlChars` strips `\u0000-\u001F` and `\u007F` before scheme checks (`java\tscript:` prevention).
   - `sanitizeHttpUrl` permits strictly `http:`/`https:` (plus single-slash `/path` excluding `//` and `/\` when `allowRelative: true`); `validateUrl` in `sanitize.ts` delegates directly to `sanitizeHttpUrl`. `sanitizeEmailHref` additionally permits `mailto:`, `tel:`, and `#anchor` (rejecting whitespace, quotes, and `<`/`>`).
   - `sanitizeCss` runs a **6-pass fixed-point loop** stripping `/*...*/` comments, decoding **both** CSS hex escapes (`\([0-9a-fA-F]{1,6})\s?`) and CSS Syntax Level 3 non-hex backslash escapes (`\\([^\r\n\f0-9a-fA-F])`), removing stray `\`, re-running `stripAsciiControlChars` post-decode inside every pass, stripping `<`/`>`, `@import`, `@charset`, `@namespace`, `expression(`, `behavior:`, `-moz-binding:`, `javascript:`, `vbscript:`, `data:text/html`, replacing `(?:-webkit-)?image-set(...)` with `none`, and validating every `url(...)` via `sanitizeCssAssetUrl`.
   - `sanitizeCssDeclarationValue` and `buildSafePerPageBgCss` lock Branding Studio background overrides (`LoginPreviewShell.tsx`) to allowlisted color, gradient direction, fit, position, and validated asset URLs.
2. **Fail-Closed HTML & Structural SVG Icon Sanitization (`src/core/common/sanitize-rich-content.ts`, `278L`; `src/core/common/sanitize-svg.ts`, `75L`):**
   - `sanitizeRichHtml` and `sanitizeEmailHtml` enforce strict `DOMPurify` tag/attribute allowlists (`FORBID_TAGS` includes `script`, `style`, `iframe`, `object`, `embed`, `form`, `input`, `button`, `base`, `link`, `meta`, `svg`, `math`, `template`; `FORBID_ATTR` blocks `srcdoc`, `formaction`, `ping`; `ALLOW_DATA_ATTR: false`).
   - Post-purify DOM hardening (`hardenSanitizedDomTree`) validates `<a href>` via `sanitizeEmailHref`, forces `rel="noopener noreferrer"` on `target="_blank"`, validates `<img|source src>` and every `srcset` candidate, and passes `[style]` through `sanitizeCss`.
   - Inline transactional email glyph SVGs (`data:image/svg+xml,...`) are gated by `isSafeInlineIconSvg` (`sanitize-svg.ts`), which rejects XML entities (`XML_ENTITY_RE`), parses via `DOMParser("image/svg+xml")` with zero `parsererror`, requires root `<svg>`, permits only geometric tags (`svg`, `g`, `path`, `circle`, `rect`, `polygon`, `line`, `polyline`), and allows only safe geometric attributes (`xmlns`, `viewbox`, `fill`, `stroke`, `stroke-width`, `width`, `height`, `d`, `cx`, `cy`, `r`, `x`, `y`, `rx`, `ry`, `points`, `x1`, `y1`, `x2`, `y2`).
   - `unwrapSanitizedEmailHtmlBlocks` parses TipTap HTML inside an isolated `DOMParser` document instead of mutating live DOM nodes.
3. **Editor, Iframe Sandbox & Safe Link Consumers:**
   - Hardened `RichTextEditor.tsx`, `EmailHtmlBlockView.tsx`, `ButtonDesigner.tsx`, `SocialBlock.tsx`, `LinkPopover.tsx`, `ImageInsert.tsx`, and `templatePreviewHelpers.ts`.
   - Email history (`HistorySection.tsx:122,179,213`) renders `sanitizeEmailHtml(emailBody)` inside `sandbox=""` with attachment URLs gated by `sanitizeHttpUrl(..., { allowRelative: true })`; compose/template previews (`EmailPreviewDialog.tsx:196,349`, `PreviewDialog.tsx:89,203`) render `DOMPurify`-cleaned markup in `sandbox="allow-same-origin"` (no `allow-scripts`, resize measurement only).
   - `WidgetCustom` (`widgets.tsx:561,586`) gates `props.url` via `sanitizeHttpUrl` and enforces `sandbox="allow-scripts"` (**omitting `allow-same-origin`**).
   - Outbound links and `window.open` targets in `ReportsView.tsx`, `RegulationCard.tsx`, `QuickLinksCard.tsx`, `AccountHeroCard.tsx`, and `CreateTenantSuccess.tsx` enforce `sanitizeHttpUrl` + `noopener,noreferrer`.
4. **Client CSV Formula Neutralization (`src/core/common/sanitize-csv.ts`, `47L`):**
   - `neutralizeCsvFormulaValue`, `sanitizeCsvCell`, and `sanitizeCsvMinimalCell` prefix an apostrophe (`'`) on OWASP CWE-1236 triggers (`=`, `+`, `-`, `@`, `\t`, `\r`, `\n`), including after leading ASCII whitespace, soft hyphens, zero-width spaces, or Unicode bidi formatting characters. Applied across all `5` client exporters (`generic-crud-view.tsx`, `excelReportExport.ts`, `crmReportsCsvExport.ts`, `activity-csv.utils.ts`, `useComplianceAuditViewModel.ts`).

---

## 4. Area C — Cross-Origin `postMessage`, Studio Bridges & Plugin Isolation (`TH-WEB-03`)

Implemented across `16` files in `c036eb63e`:

1. **Shared Validator Contract (`src/core/common/postmessage-security.ts`, `201L`):**
   - **Dual Source + Origin Verification:** `isTrustedSameOriginParentMessage` requires `event.origin === window.location.origin && event.source === window.parent`; `isTrustedSameOriginIframeMessage` requires `event.origin === window.location.origin && event.source === iframe.contentWindow`; `postToSameOriginParent` refuses top-level `window.parent === window` dispatches and never uses `"*"` targetOrigin.
   - **Strict Runtime Schemas & Prototype Guards:** `parseStudioThemeMessage`, `parseStudioDraftUpdateMessage` (`1 MiB` bound per JSON slot, regex-bounded `activeAuthPage`), and `parseDashboardSettingsUpdateMessage` (allowlisted keys, rejecting `__proto__`/`constructor`/`prototype` via `isPlainRecord`).
   - **Navigation & Plugin Origin Guards:** `isSafeInternalRoutePath` blocks protocol-relative `//evil.com`, `/\`, backslashes, control chars, and external schemes; `validateExternalPluginOriginUrl` requires `https:` in production (allowing `http://localhost` / `127.0.0.1` only when `isDev`); `isSafeFederationIdentifier` blocks `__proto__`/`window`/`document` container hijacks.
2. **Customization Studio (`DashboardLayoutPreview.tsx`, `DashboardPreviewShell.tsx`, `LoginPreviewShell.tsx`, `useStudioBridge.ts`, `usePreviewMode.ts`):** All listeners validate `event.origin`, `event.source`, and runtime message schemas with explicit `removeEventListener` cleanup.
3. **Plugin SDK & Tier 1 Federation:**
   - `PluginBridge.ts` (`143L`) enforces `event.source === iframe.contentWindow`, exact origin matching (permitting `"null"` only when `!sandboxHasSameOrigin`), runtime `parsePluginToHostMessage` schema validation, and fail-closed `canRelaySecrets()` (`this.sandboxHasSameOrigin && this.isHttpsOrigin`). `PluginAuthRelay.ts` checks `this.bridge.canRelaySecrets()` before delivering scoped tokens so opaque `sandbox` iframes never receive access tokens.
   - `PluginFrame.tsx` (`142L`) validates `frontendUrl` via `validateExternalPluginOriginUrl(..., { allowSameOrigin: false })`, mounts `<iframe sandbox="allow-scripts allow-forms allow-popups allow-popups-to-escape-sandbox allow-storage-access-by-user-activation">` (intentionally omitting `allow-same-origin`), and clamps `RESIZE` heights to `[200, 4000]`. `PluginNavigationBridge.ts` enforces `isSafeInternalRoutePath`.
   - `federation-config.ts` and `ModuleFederationLoader.tsx` (`155L`) validate federated `baseUrl`, module paths (`./*` without `..`), `remoteScope`, and resolve `<script>` elements via `Array.from(document.scripts)` instead of CSS selector string interpolation.

---

## 5. JSENTINEL External Scan Reconciliation & Verification Evidence

| JSENTINEL IDs | Scanner Claim | Authoritative Disposition | Verification / Fix Reference |
|---|---|---|---|
| **`F01, F31–F36, F39, F40, F42, F47`** | `postMessage` wildcard / worker / `message` listeners in chunks | **False Positive** — third-party internals (`axios` `queueMicrotask` shim contradicted by `F47`, `canvas-confetti` worker, `@microsoft/signalr` SSE, Next.js `polyfill-nomodule.js`) | Closed in triage (`JSENTINEL_FINDINGS_TRACEABILITY_MATRIX.md`). |
| **`F04, F05, F08`** | DOM `innerHTML` / `dangerouslySetInnerHTML` in React/libraries | **False Positive** — `react-dom@19.3.1`, `styled-jsx@3.2.1` (nonce-capable), `@radix-ui/react-scroll-area` (nonce-capable) | Closed in triage; Report-Only Trusted Types telemetry active (`ed2a07b3e`). |
| **`F03, F06, F07`** | `layout.tsx` `PRE_PAINT_INIT_SCRIPT` & `sw-register` `<Script>` | **False Positive (Static Constants) -> Nonce-Hardened** | `nonce={nonce}` attached to `#scripe-pre-paint`; `sw-register` moved to `app-provider.tsx` client `useEffect` (`ed2a07b3e`). |
| **`F02, F10, F11, F28–F30` (`PB02, PB05`)** | Missing `CSP`, `XCTO`, `XFO`, `PP`, `RP`, `COOP` on live host | **Confirmed Live Drift + Residual Hardening** | Single nonce CSP, preview-scoped `SAMEORIGIN`, `COOP`, `RP`, `PP` (`interest-cohort=()` removed), `HSTS`, `no-store` (`ed2a07b3e`, `ed4c1e414`, `84be82539`) + Vercel deploy required. |
| **`F41, F48` (`PB01, PB11`)** | `usePreviewMode.ts` `window` message listener | **Origin-Checked -> Defense-in-Depth Hardened** | Added `event.source` + runtime schema guards in `postmessage-security.ts` (`c036eb63e`). |
| **`PB03` (`EP32–EP39, EP67`)** | DOM XSS playbook, social constants, Google Fonts URL | **Trigger FP -> Real App Sinks Fixed (`TH-WEB-02`)** | Closed CSS/HTML/SVG/URI/sandbox/CSV sinks (`7b4547616`, `84be82539`). |

### 5.1 Automated Verification & Permanent Regression Gates

- **Targeted Browser Security Vitest Suite (`8/8` files, `40/40` tests passing at `84be82539` state):** `proxy-security-headers.test.ts` (`5`), `api-factory-auth-wiring.test.ts` (`6`), `sanitize-xss-and-css-hardening.test.ts` (`5`), `security-hardening.test.ts` (`7`), `rich-text-editor/sanitize.test.ts` (`7`), `excelReportExport.test.ts` (`3`), `studio-postmessage-security.test.tsx` (`4`), and `PluginBridgeAndFrameSecurity.test.tsx` (`3`).
- **Build, Typecheck, Lint & Architecture Gates (at `84be82539`):**
  - `scripe build frontend`: **`100% HEALTHY • SUCCESS`** (`208/208` routes, `0` errors, `0` warnings).
  - `tsc --noEmit --incremental false`: **`0` errors**.
  - `scripe lint frontend --quiet` (`oxlint`, including `no-eval`, `react/jsx-no-target-blank`, `no-script-url`, `react/no-danger`): **`100% HEALTHY • SUCCESS`**.
  - `scripe arch-check --target frontend --json`: **`frontendScore: 92`**, **`critical: 0`** (`0` violations on `sec-browser` files under `FE-035` source-map/unsanitized-HTML & `FE-036` `postMessage` origin rules).
- **Known Out-of-Scope Test Failure:** In an earlier full-suite run, `src/modules/crm/opportunities/src/presentation/views/OpportunityDetailView.test.tsx:252` failed asserting a persisted `scripe:crm:deal-package:...` key (`expected null not to be null`) introduced alongside storage scope isolation (`@sec-storage`); tracked separately for `@sec-storage`.
