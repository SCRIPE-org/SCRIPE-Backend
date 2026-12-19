# Frontend runtime and identity boundary

The SCRIPE frontend migration targets a React 19 client with TanStack Router and a private Node host. This guide supersedes frontend deployment, forwarding and header instructions in the linked federation and security baselines. Keep their audit results attached to the original commits. Verify the new build independently before promotion.

## Build and origin configuration

1. Run `scripe build frontend`. Ship `SCRIPE-Frontend/dist/` and `SCRIPE-Frontend/build-server/` together. Run `node build-server/host.mjs` from that release directory. Static hosting alone bypasses per-request HTML handling and the session relay.
2. Set `VITE_APP_URL`, `VITE_AUTH_URL` and `VITE_API_URL` for the target environment **before building**. Vite exposes `VITE_*` and the compatibility `NEXT_PUBLIC_*` values to browsers. Supply the same public origins to the Node process at runtime for CSP, docs links and redirect validation. Rebuild after changes. Use the same API base path as the backend, normally ending in `/api`.
3. At runtime set `SCRIPE_PUBLIC_ORIGINS` to comma-separated, explicit HTTPS origins for the app, auth site and every approved workspace or verified custom domain. Reconcile new and revoked domains with this list. A DNS wildcard alone grants no host access. With no list, the host defaults to loopback origins on `PORT` (default 3000).
4. Set `SCRIPE_API_INTERNAL_URL` to the HTTPS API base including `/api`. With `RequireCloudflareOriginVerification` enabled, use the Cloudflare-proxied API hostname. The edge supplies the configured verification header (default `X-Scripe-Origin-Verify`). A direct request without that header returns 403. The relay uses the configured origin and appends the canonical API route, so a path prefix cannot reroute the relay. Keep `SCRIPE_SESSION_RELAY_HMAC_SECRET` paired with the backend relay secret and server-only. Inject secrets through the deployment secret store. Keep private values out of public build variables, artifacts and logs.

## Reverse proxy

Terminate TLS at a trusted edge. Preserve the validated Host header and keep the Node listener private. Send these exact POST paths to the frontend host.

| Session operations | SSO operations |
| --- | --- |
| `/api/auth/session/establish` | `/api/auth/sso/bind` |
| `/api/auth/session/refresh` | `/api/auth/sso/consume-binding` |
| `/api/auth/session/logout` | |

Route other API traffic and SignalR `/hubs` requests including upgrades to .NET. Serve the application documents and assets through Node.

For the authenticated proxy mode, use one loopback proxy hop. Configure an independent 32-byte lowercase hex `SCRIPE_TRUSTED_PROXY_SECRET`. Strip client-supplied `X-Scripe-Proxy-Secret` and `X-Scripe-Client-IP`, then set each exactly once with the proxy key and the verified client IP. The host rejects untrusted relay requests in this mode. Without a proxy key it uses the socket peer, so a shared proxy can collapse client rate limits. See `SCRIPE-Frontend/server/plugin.ts` and `server/host.ts`.

## Release checks

- Verify direct navigation and reload for public, authenticated, tenant and custom-domain pages in English and Arabic, including RTL. Check sign-in, SSO binding, refresh and logout using approved non-production accounts.
- Confirm each HTML response carries one nonce policy and a fresh matching script nonce. Require `Cache-Control: no-store` on authenticated HTML and redirects. The `private` directive alone still permits browser storage. Inspect `src/proxy.ts` and `server/document.ts`.
- Check preview framing exceptions, API and offline resource policies, and public `/assets/` handling against `server/headers.ts` and `src/core/config/security-headers.ts`. Confirm no secret is present in the browser bundle.
- Verify disallowed hosts and invalid proxy credentials fail closed. Check that backend authorization, tenant resolution and cookie rotation still govern identity. Record results against the exact candidate commits.

Development uses the frontend on 3000 and the backend on 5035. The optional comparison instance on 3001 requires its own explicit development CORS origin. Keep local overrides separate from production.
