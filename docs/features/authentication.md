# Operational User Authentication & Session Management

> Operational User login, HS256 JWT tokens, HttpOnly refresh cookie rotation, ordered security walls, and fail-closed revocation.

---

## Overview

The authentication pipeline validates operational User credentials via `$s2$` SHA-256 Base64 pre-hashed BCrypt (work factor 12), issues lean HMAC-SHA256 JWT access tokens paired with dynamically named `BrandingSettings` `HttpOnly` refresh cookies (`{CookiePrefix}_refresh_token`), enforces `HybridMfaPolicy` and ordered post-login walls (`MustChangePassword` -> `RequireMfaEnrollment`), and enforces instant fail-closed revocation (`scripe_iat_ms` +5ms cutoff & Redis JTI denylist). All authentication events are audit-logged.

---

## Architecture

```mermaid
sequenceDiagram
    participant Client as React 19 + TanStack Router (useAppStore)
    participant CookieMW as CookieAuthMiddleware
    participant JwtEvents as OnTokenValidated / Pipeline
    participant Controller as UserAuthController
    participant Issuer as ISessionIssuerService
    participant Crypto as PasswordHasher / OtpService
    participant Revocation as IAccountRevocationCache

    Client->>Controller: POST /api/v1/auth/user/login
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

## API Endpoints (`/api/v1/auth/user`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/user/login` | ❌ | Operational User login (`tenantId` decrypted fail-closed `422`, or workspace discovery) |
| `POST` | `/api/v1/auth/user/discover-workspaces` | ❌ | Discover candidate workspaces by email (`.IgnoreQueryFilters()` with active/deleted guards) |
| `POST` | `/api/v1/auth/user/refresh` | ❌ | Rotate HttpOnly `{CookiePrefix}_refresh_token` / body token (capped by `AbsoluteExpiresAt`) |
| `POST` | `/api/v1/auth/user/logout` | ❌ | `[AllowAnonymous]` Revoke refresh token & evict session cookies (`204 No Content`) |
| `GET` | `/api/v1/auth/user/principal` | ✅ | Get current authenticated User profile & live RBAC/ABAC state |
| `GET` | `/api/v1/auth/user/password-policy` | ❌ | `[AllowAnonymous]` Retrieve tenant-aware password complexity requirements |
| `POST` | `/api/v1/auth/user/request-password-reset` | ❌ | Uniform `202 Accepted` OTP or magic-link challenge (`password-reset` limiter: `5/15m`) |
| `POST` | `/api/v1/auth/user/verify-reset-otp` | ❌ | Validate OTP/magic link & issue single-use `ResetGrantToken` (does not consume OTP) |
| `POST` | `/api/v1/auth/user/reset-password` | ❌ | Mutate `$s2$` hash via `ResetGrantToken`, revoke all sessions, return `204 No Content` (no auto-login) |
| `POST` | `/api/v1/auth/user/force-change-password` | ✅ | Clear mandatory password rotation (`mcp=true`) and reissue rotated `TokenResponse` |
| `POST` | `/api/v1/auth/user/impersonate/{id}` | `users.impersonate` + Sudo | Start User impersonation (`8h` hard non-extendable cap) |
| `POST` | `/api/v1/auth/user/stop-impersonation` | ❌ / Cookie | Validate original & target revocation before restoring `TokenResponse` |
| `GET` | `/api/v1/auth/user/sessions` | ✅ | List active sessions (`DeviceInfo`, `IpAddress`, `ExpiresAt`, `AbsoluteExpiresAt`) |
| `DELETE` | `/api/v1/auth/user/sessions/{tokenId}` | ✅ | Revoke specific session by encrypted ID |
| `POST` | `/api/v1/auth/user/sessions/revoke-all` | ✅ | Revoke other sessions while preserving the matching current refresh token, if present |
| `GET` | `/api/v1/auth/user/security-log` | ✅ | Personal security activity log |

---

## Backend Implementation

### Login & Pre-Auth Tenant Scoping

1. **Controller** receives `UserLoginRequest` (`identifier`, `password`, optional encrypted `tenantId`, `staySignedIn`, `deviceInfo`, `isPlatformUser`).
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

JWTs are intentionally **lean** (HS256 signed, roles/permissions are resolved live from `IUserPermissionCache` on every request):

```json
{
  "jti": "c9f1a4d2b8e74f0192b3a4c5d6e7f809",
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier": "{userId}",
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name": "{username}",
  "principal_type": "user",
  "operational_user": "true",
  "tenantId": "{tenantId}",
  "hierarchy_path": "{path}",
  "imp": "{impersonatorUserId}",
  "iat": 1795435200,
  "scripe_iat_ms": 1795435200412,
  "exp": 1795437000
}
```

- A User token requires exactly one `principal_type="user"` and one `operational_user="true"` claim. `imp` is present only during impersonation. The issuer adds `mcp` and `mfa_enroll` only when the corresponding action is required.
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

- The Vite client keeps access tokens in memory. The persisted session hint includes the account family and required actions. Refresh validates the HttpOnly cookie before protected access.
- The Node session host routes operational User refreshes to `/api/v1/auth/user/refresh` and CustomerAccount refreshes to `/api/v1/auth/customer-account/refresh`. Keep the family unchanged across password changes and MFA enrollment.
- The route guard handles mandatory password change before mandatory MFA enrollment.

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

- [CustomerAccount authentication](user-authentication.md) covers customer login and enrollment.
- [Profile Management](profile-management.md) — Account Console (`/api/v1/account/*`) & in-place password rotation
