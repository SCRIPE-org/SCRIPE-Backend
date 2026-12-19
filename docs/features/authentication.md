# Authentication & Session Management

> Admin login, HS256 JWT tokens, HttpOnly refresh cookie rotation, ordered security walls, and fail-closed revocation.

---

## Overview

The authentication pipeline validates admin credentials via `$s2$` SHA-256 Base64 pre-hashed BCrypt (work factor 12), issues lean HMAC-SHA256 JWT access tokens paired with dynamically named `BrandingSettings` `HttpOnly` refresh cookies (`{CookiePrefix}_refresh_token`), enforces `HybridMfaPolicy` and ordered post-login walls (`MustChangePassword` -> `RequireMfaEnrollment`), and enforces instant fail-closed revocation (`scripe_iat_ms` +5ms cutoff & Redis JTI denylist). All authentication events are audit-logged.

---

## Architecture

```mermaid
sequenceDiagram
    participant Client as React 19 + TanStack Router (useAppStore)
    participant CookieMW as CookieAuthMiddleware
    participant JwtEvents as OnTokenValidated / Pipeline
    participant Controller as AdminAuthController
    participant Issuer as ISessionIssuerService
    participant Crypto as PasswordHasher / OtpService
    participant Revocation as IAccountRevocationCache

    Client->>Controller: POST /api/v1/auth/admin/login
    Controller->>Crypto: Verify $s2$ + Check LoginLockoutThreshold (5 / 15m)
    alt HybridMfaPolicy Requires Second Factor
        Issuer-->>Client: { requires2FA: true, twoFactorPendingToken (5m) }
    else Authenticated Primary Factor
        Issuer->>Issuer: Evaluate mcp (MustChangePassword) -> mfa_enroll (RequireMfaEnrollment)
        Issuer->>Revocation: Bind scripe_iat_ms + jti + MaxConcurrentSessions eviction
        Issuer-->>CookieMW: TokenResponse (30m default JWT + RefreshToken)
        CookieMW-->>Client: Set HttpOnly {CookiePrefix}_refresh_token cookie & strip body refreshToken
    end
    Client->>JwtEvents: Bearer JWT on Protected Endpoint
    JwtEvents->>Revocation: Verify scripe_iat_ms > revokedAt+5ms, jti & imp not revoked
    JwtEvents-->>Client: Enforce TrustedCidr -> MustChangePasswordMiddleware -> RequireMfaEnrollmentMiddleware
```

---

## API Endpoints (`/api/v1/auth/admin`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/admin/login` | ❌ | Admin login (`tenantId` decrypted fail-closed `422`, or workspace discovery) |
| `POST` | `/api/v1/auth/admin/discover-workspaces` | ❌ | Discover candidate workspaces by email (`.IgnoreQueryFilters()` with active/deleted guards) |
| `POST` | `/api/v1/auth/admin/refresh` | ❌ | Rotate HttpOnly `{CookiePrefix}_refresh_token` / body token (capped by `AbsoluteExpiresAt`) |
| `POST` | `/api/v1/auth/admin/logout` | ❌ | `[AllowAnonymous]` Revoke refresh token & evict session cookies (`204 No Content`) |
| `GET` | `/api/v1/auth/admin/principal` | ✅ | Get current authenticated admin profile & live RBAC/ABAC state |
| `GET` | `/api/v1/auth/admin/password-policy` | ❌ | `[AllowAnonymous]` Retrieve tenant-aware password complexity requirements |
| `POST` | `/api/v1/auth/admin/request-password-reset` | ❌ | Uniform `202 Accepted` OTP or magic-link challenge (`password-reset` limiter: `5/15m`) |
| `POST` | `/api/v1/auth/admin/verify-reset-otp` | ❌ | Validate OTP/magic link & issue single-use `ResetGrantToken` (does not consume OTP) |
| `POST` | `/api/v1/auth/admin/reset-password` | ❌ | Mutate `$s2$` hash via `ResetGrantToken`, revoke all sessions, return `204 No Content` (no auto-login) |
| `POST` | `/api/v1/auth/admin/force-change-password` | ✅ | Clear mandatory password rotation (`mcp=true`) and reissue rotated `TokenResponse` |
| `POST` | `/api/v1/auth/admin/impersonate/{id}` | ✅ + Sudo | Start SuperAdmin impersonation (`8h` hard non-extendable cap) |
| `POST` | `/api/v1/auth/admin/stop-impersonation` | ❌ / Cookie | Validate original & target revocation before restoring `TokenResponse` |
| `GET` | `/api/v1/auth/admin/sessions` | ✅ | List active sessions (`DeviceInfo`, `IpAddress`, `ExpiresAt`, `AbsoluteExpiresAt`) |
| `DELETE` | `/api/v1/auth/admin/sessions/{tokenId}` | ✅ | Revoke specific session by encrypted ID |
| `POST` | `/api/v1/auth/admin/sessions/revoke-all` | ✅ | Revoke all other active sessions (`scripe_iat_ms` cutoff + refresh family revoke) |
| `GET` | `/api/v1/auth/admin/security-log` | ✅ | Personal security activity log |

---

## Backend Implementation

### Login & Pre-Auth Tenant Scoping

1. **Controller** receives `AdminLoginRequest` (`identifier`, `password`, optional encrypted `tenantId`, `staySignedIn`, `deviceInfo`, `isPlatformAdmin`).
2. **Pre-auth decryption**: Non-empty `tenantId` is decrypted via `IIdEncryptionService`; malformed IDs fail closed with `422 InvalidId` (zero `Guid.TryParse` fallback).
3. **Anonymous lookup guards**: Pre-auth `.IgnoreQueryFilters()` queries explicitly filter `!IsDeleted`, `IsActive`, tenant status, and lockout predicates.
4. **Password & Lockout check**:
   - Exceeding `TenantSettings.LoginLockoutThreshold` (default `5`) locks out for `LoginLockoutMinutes` (default `15m`) before password hashing runs.
   - `PasswordHasher` verifies `$s2$` (SHA-256 Base64 pre-hash + BCrypt wf 12) and seamlessly verifies legacy `$2a$/$2b$/$2y$` hashes.
5. **Hybrid MFA & Policy Ordering**:
   - `ISessionIssuerService` checks `HybridMfaPolicy`; when required across password, SSO, SAML, magic-link, or OTP flows, it withholds session JWTs and issues a single-use 5-minute `TwoFactorPendingToken`.
   - `Verify2FACommandHandler` enforces distributed brute-force locking via `TwoFactorAttemptLockHelper`.
   - When session tokens issue, `mcp` (`MustChangePassword`) is evaluated strictly before `mfa_enroll` (`RequireMfaEnrollment`).

### JWT Token Claims (`JwtService.cs`)

JWTs are intentionally **lean** (HS256 signed, roles/permissions are resolved live from `IAdminPermissionCache` on every request):

```json
{
  "jti": "c9f1a4d2b8e74f0192b3a4c5d6e7f809",
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier": "{adminId}",
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name": "{username}",
  "admin": "true",
  "tenantId": "{tenantId}",
  "hierarchy_path": "{path}",
  "mcp": "false",
  "mfa_enroll": "false",
  "imp": "{impersonatorAdminId}",
  "iat": 1795435200,
  "scripe_iat_ms": 1795435200412,
  "exp": 1795437000
}
```

- **Default Lifetime**: `30 minutes` (`JwtOptions.ExpiryMinutes = 30`), reconciled per tenant via `SessionPolicyDto`.
- **Revocation Validation (`OnTokenValidated`)**: Checks `IAccountRevocationCache` for both principal and impersonator (`imp`) using `scripe_iat_ms` against `revokedAt + 5ms`, plus Redis `jti` denylist and `.IgnoreQueryFilters()` live active checks.

### Refresh Token Ceilings & Cookie Transport

- **Dynamic Cookie Names (`BrandingSettings`)**: `CookieAuthMiddleware` reads/sets `{CookiePrefix}_refresh_token` (`scripe_refresh_token` in Production config, fallback `scr_refresh_token`) across `/login`, `/refresh`, `/force-change-password`, `/change-password`, `/impersonate`, `/stop-impersonation`, and `/logout`.
- **Immutable `AbsoluteExpiresAt` Bounds (`SessionIssuerService.PolicyHelpers.cs`)**:
  - Standard non-persistent sessions (`StaySignedIn = false`): rolling `SessionTimeoutMinutes` (fallback `24h`), capped at `AbsoluteExpiresAt = 24h`.
  - Extended sessions (`StaySignedIn = true`): rolling `RefreshExpiryDays` (default `7d`), capped at `AbsoluteExpiresAt = Max(RefreshExpiryDays * 4, 30) days`.
  - Impersonation sessions: non-extendable `8h` hard ceiling.
- **Persistence**: `IdentityDbContext.SaveChangesAsync` automatically hashes `RefreshToken.Token` and `ReplacedByToken` via SHA-256 hex digest.
- **Concurrency Quota**: `MaxConcurrentSessions` evicts oldest sessions on issuance.

---

## Frontend Integration (`SCRIPE-Frontend`)

- **Memory-Only Access Tokens**: `useAppStore` (`src/core/store/useAppStore.ts`) stores `accessToken`, `mustChangePassword`, and `requireMfaEnrollment` in memory only (no `localStorage` tokens; no persisted `defaultRedirectPath`).
- **Shared 401 Mutex (`src/core/services/api-factory.ts`)**: All module `ApiService` clients share `activeRefreshHandler`, `activeLogoutHandler`, and `withCredentials: true` for seamless `HttpOnly` refresh rotation.
- **Proxy & RouteGuard**: `src/proxy.ts` inspects `scr_auth_state` edge cookie and safe redirect targets; `RouteGuard.tsx` orders `PendingPayment -> mcp -> mfa_enroll` (`MFA_ENROLL_ALLOWED_ROUTES`) and gates SignalR connections until remediation completes.

---

## Security Summary

| Feature | Implementation |
|---|---|
| **Password Hashing** | Versioned `$s2$` SHA-256 Base64 pre-hash + BCrypt (work factor 12); legacy `$2a$/$2b$/$2y$` verified transparently |
| **Password Reuse & Breach Checks** | `PasswordHistory` (default 5, 0-24) + `8,616`-entry breached password denylist |
| **Account Lockout** | Default `5` failed attempts -> `15 minute` lockout (`TenantSettings` / `Security`) |
| **OTP & Recovery** | `Verification:VerifierKey` HMAC-SHA256 OTPs + `ResetGrantToken` -> `204 No Content` no-auto-login reset |
| **Fail-Closed Revocation** | `MarkRevokedAsync` (+5ms cutoff) + Redis `jti` denylist + `imp` impersonator check |
| **Dynamic Cookies** | `BrandingSettings` `HttpOnly SameSite` cookies managed by `CookieAuthMiddleware` |

---

## Related Features

- [User Authentication](user-authentication.md) — End-user auth parity & `Require2FA` guards
- [Profile Management](profile-management.md) — Account Console (`/api/v1/account/*`) & in-place password rotation
