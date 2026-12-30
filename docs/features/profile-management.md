# Profile & Account Console Management

> Self-service Account Console (`/api/v1/account/*`), principal context, avatar management, in-place password rotation, sessions, and Sovereign security controls.

---

## Overview

Authenticated operational Users manage their profile dossier, avatar, security posture, active sessions, notifications, and PAT/SSO integrations through `AccountController` (`/api/v1/account/*`), while self-service password mutation (`POST /api/v1/users/{id}/change-password`) rotates session tokens in place without triggering premature logout. Sensitive mutations enforce session-bound **Sudo elevation** (`X-Sudo-Token` / `scripe_sudo_token` HMAC ticket) via `SudoService` and `TwoFactorAttemptLockHelper`.

---

## API Endpoints

### Account Console & Profile (`/api/v1/account`, `/api/v1/auth/user`, `/api/v1/users`)

| Method | Route | Auth / Gate | Description |
|--------|-------|-------------|-------------|
| `GET` | `/api/v1/auth/user/principal` | Bearer (`OperationalUserOnly`) | Get current authenticated User profile, permissions, and tenant scope |
| `GET` | `/api/v1/account/context` | Bearer (`OperationalUserOnly`) | Consolidated Account Console state + active Sudo elevation status |
| `GET` | `/api/v1/account/dossier` | Bearer (`OperationalUserOnly`) | Retrieve personal profile details and account dossier fields |
| `PUT` | `/api/v1/account/dossier` | Bearer (`OperationalUserOnly`) | Update profile details (`FirstName`, `LastName`, `StaffCode`, `Bio`, availability) |
| `POST` | `/api/v1/account/dossier/change-identity` | Bearer + **Sudo** | Change primary email/phone with verification proof |
| `POST` | `/api/v1/account/dossier/avatar` | Bearer (`OperationalUserOnly`) | Upload/replace profile avatar image |
| `DELETE` | `/api/v1/account/dossier/avatar` | Bearer (`OperationalUserOnly`) | Remove profile avatar and reset default |
| `GET` | `/api/v1/account/security` | Bearer (`OperationalUserOnly`) | Read MFA, passkeys, CIDR allowlist, support PIN, and succession custodian |
| `PUT` | `/api/v1/account/security` | Bearer + **Sudo** | Mutate sovereign security posture and CIDR rules |
| `GET` | `/api/v1/account/sessions` | Bearer (`OperationalUserOnly`) | List active sessions (`ExpiresAt`, `AbsoluteExpiresAt`, device, IP) |
| `DELETE` | `/api/v1/account/sessions/{sessionId}` | Bearer (`OperationalUserOnly`) | Terminate a specific session |
| `POST` | `/api/v1/account/sessions/revoke-all` | Bearer + **Sudo** | Revoke all active sessions & clear cookies |
| `GET` | `/api/v1/account/activity` | Bearer (`OperationalUserOnly`) | Inspect personal security audit history |
| `POST` | `/api/v1/users/{id}/change-password` | Bearer (self-service) | Validate current password & `$s2$` policy, revoke siblings, return rotated `200 OK TokenResponse` |
| `POST` | `/api/v1/auth/user/force-change-password` | Bearer (exempt from `mcp` wall) | Clear `MustChangePassword` (`mcp=true`) and return rotated `TokenResponse` |

---

## Backend Implementation

### In-Place Self-Service Password Rotation (`ChangeUserPasswordCommand`)

1. **Strict Self-Service & Anti-Impersonation**: Refuses calls targeting another User or executed inside an active impersonation session.
2. **Current Credential & Policy Validation**:
   - Verifies current password via `IPasswordHasher.Verify` (`$s2$` or legacy `$2a$/$2b$/$2y$`).
   - Optionally validates `TwoFactorCode` when 2FA is active.
   - Enforces tenant password complexity (`ITenantPasswordValidator`), `8,616`-entry `BreachedPasswordChecker`, and `PasswordHistory` reuse window (default `5`, configurable `0-24`).
3. **In-Place Atomic Rotation**:
   - Persists `$s2$` SHA-256 Base64 pre-hash + BCrypt (work factor 12) digest and records `PasswordHistory`.
   - Stamps `IAccountRevocationCache.MarkRevokedAsync` (`revokedAt + 5ms`) and revokes sibling `RefreshToken` rows.
   - Issues fresh `TokenResponse` synced to the caller's session via `CookieAuthMiddleware` (stripping body `refreshToken` into `{CookiePrefix}_refresh_token` `HttpOnly` cookie and returning fresh `accessToken` for `useAppStore`).

### Forced Password Rotation & Enrollment Ordering (`mcp` -> `mfa_enroll`)

- When `MustChangePassword` triggers (`mcp=true`), `MustChangePasswordMiddleware` (Stage 24) blocks general API routes with `403 Forbidden` while whitelisting `/force-change-password`, `/change-password`, `/principal`, `/refresh`, `/logout`, `/password-policy`, and `/health`.
- Clearing `mcp` via `POST /api/v1/auth/user/force-change-password` evaluates `HybridMfaPolicy` / `RequireMfaEnrollment`; if tenant policy requires 2FA (`Require2FA = true`) and none is enrolled, `mfa_enroll=true` activates in Stage 25 (`RequireMfaEnrollmentMiddleware`) until TOTP or Passkey enrollment completes.

### Sudo Step-Up Elevation (`SudoService`)

- High-risk Account Console changes (federated linking initiation, CIDR rules, PAT creation/rotation, `revoke-all`, succession, account deactivation) require `X-Sudo-Token` / `scripe_sudo_token`.
- `SudoService` verifies anti-downgrade factors (Passkey/WebAuthn > TOTP > Password), enforces `TwoFactorAttemptLockHelper` (`5` failures / `15m`), and binds `15-minute` (`900s`) HMAC-SHA256 tickets to `(UserId, SessionIdHash, MethodUsed)`.

---

## Security Controls

| Feature | Implementation |
|---|---|
| **Self-Service Boundary** | Self-service only on `change-password` & `/account/*`; impersonation blocked on password change |
| **Token Continuity** | In-place rotation updates `CookieAuthMiddleware` HttpOnly cookie + returns fresh `TokenResponse` without sudden 401 drops |
| **Session-Bound Sudo** | 15-minute HMAC-SHA256 elevation bound to active session & protected by distributed brute-force lock |
| **No Plaintext Secrets** | `$s2$` password hashes, `PasswordHistory`, SHA-256 `RefreshTokens`, `[AuditRedacted]` DTO/PII fields |

---

## Related Features

- [Authentication](authentication.md) — Operational User login, JWT claims, `AbsoluteExpiresAt` bounds, and Frontend MVVM security
- [CustomerAccount authentication](user-authentication.md) — Customer `/change-password` and `/force-change-password` parity
