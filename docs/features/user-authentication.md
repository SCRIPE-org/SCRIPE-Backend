# User Authentication

> End-user registration, login, external provider federation, HMAC OTP verification, no-auto-login password recovery, in-place password rotation, and Hybrid MFA.

---

## Overview

The User Authentication pipeline mirrors Admin Auth guarantees for customer-facing accounts (`identity.Users`) under `/api/v1/auth/user`, backed by the unified `ISessionIssuerService`, `$s2$` password hashing, `Verification:VerifierKey` HMAC-SHA256 OTP storage, `HybridMfaPolicy`, and `BrandingSettings` `HttpOnly` cookies.

---

## API Endpoints (`/api/v1/auth/user`)

### Core Session & Password Parity (`/api/v1/auth/user`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/user/login` | ❌ | User login (`TokenResponse` or `TwoFactorPendingToken` challenge) |
| `POST` | `/api/v1/auth/user/login/{provider}` | ❌ | Authenticate via Google, Facebook, Apple, Microsoft, or tenant IdP |
| `POST` | `/api/v1/auth/user/register` | ❌ | Self-registration scoped by tenant (`TokenResponse` + verification OTP) |
| `POST` | `/api/v1/auth/user/refresh` | ❌ | Rotate HttpOnly `{CookiePrefix}_refresh_token` cookie / token (`token-refresh` limiter) |
| `POST` | `/api/v1/auth/user/logout` | ❌ | `[AllowAnonymous]` (`token-refresh`) Revoke refresh token & clear session cookies (`204 No Content`) |
| `POST` | `/api/v1/auth/user/change-password` | ✅ | Change password (`mutation-api`), revoke siblings & return rotated `200 OK TokenResponse` |
| `POST` | `/api/v1/auth/user/force-change-password` | ✅ | Complete mandatory rotation (`mcp=true`, `per-user`) & reissue `TokenResponse` |

### Verification & Recovery

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/user/verify-email` | ❌ | Verify email using 6-digit HMAC-verified OTP |
| `POST` | `/api/v1/auth/user/verify-phone` | ❌ | Verify phone number using 6-digit HMAC-verified OTP |
| `POST` | `/api/v1/auth/user/send-email-verification` | ❌ | Send email OTP (`resend-email-verification` alias; `otp` limiter) |
| `POST` | `/api/v1/auth/user/send-phone-verification` | ❌ | Send SMS OTP (`resend-phone-verification` alias; `phone-otp-send` limiter) |
| `GET` | `/api/v1/auth/user/password-policy` | ❌ | `[AllowAnonymous]` Retrieve tenant-aware password complexity rules |
| `POST` | `/api/v1/auth/user/request-password-reset` | ❌ | Request password reset OTP (`password-reset` limiter: `5/15m`) |
| `POST` | `/api/v1/auth/user/reset-password` | ❌ | Verify OTP, enforce `$s2$`/`PasswordHistory`/denylist, revoke all sessions |

### Two-Factor Auth & External Logins

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/user/2fa/enable` | ✅ | Generate TOTP secret + provisioning QR URI |
| `POST` | `/api/v1/auth/user/2fa/confirm` | ✅ | Confirm TOTP code & return backup codes (`refreshRequired: true`) |
| `POST` | `/api/v1/auth/user/2fa/verify` | ❌ | Complete login with `password + code` or single-use `twoFactorPendingToken` |
| `POST` | `/api/v1/auth/user/2fa/disable` | ✅ | Disable 2FA (`password + twoFactorCode`, fail-closed `ITfaService`, blocked if `Require2FA` without passkey) |
| `GET` | `/api/v1/auth/user/external-logins` | ✅ | List linked external identity providers |
| `POST` | `/api/v1/auth/user/external-logins/link` | ❌ | **Removed (`410 Gone`)** — direct linking retired in favor of provider sign-in flow |
| `DELETE` | `/api/v1/auth/user/external-logins/{externalLoginId}` | ✅ | Unlink external identity provider (prevents lockout of last credential) |

---

## Backend Implementation

### Verification & HMAC OTP Security (`OtpService`)

- All 6-digit OTPs in `identity.OtpCodes` are persisted as **keyed HMAC-SHA256 verifiers** signed with `Verification:VerifierKey` (minimum 32 chars required; zero plaintext or BCrypt OTP storage).
- Default expiration is `10 minutes` (`30 minutes` for password reset in `appsettings.Production.json`), capped at `5` failed verification attempts (`MaxVerificationAttempts = 5`).

### Password Policy, History & Session Continuity

- Self-registration, `/reset-password`, `/change-password`, and `/force-change-password` all validate against `ITenantPasswordValidator`, `8,616`-entry `BreachedPasswordChecker`, and `PasswordHistory` (default 5 previous hashes, up to 24), then persist a `$s2$` SHA-256 Base64 pre-hash + BCrypt (work factor 12) digest.
- Failed login and 2FA attempts lock user accounts at `5` attempts for `15 minutes` via `TenantSettings` and `TwoFactorAttemptLockHelper`.
- Authenticated `/change-password` and `/force-change-password` revoke sibling sessions, rotate the active refresh token in place via `CookieAuthMiddleware`, stamp `MarkRevokedAsync` (+5ms cutoff), and return an updated `TokenResponse`.

### Hybrid MFA & Mandatory Enrollment Parity

- `UserAuthController` enforces `HybridMfaPolicy` with `TwoFactorPendingToken` (`5m` single-use ticket) and `RequireMfaEnrollment` (`mfa_enroll=true`) ordered strictly after `MustChangePassword` (`mcp=true`).
- `DisableUser2FACommandHandler` requires self-service authentication (`currentPassword` + TOTP or backup code via fail-closed `ITfaService`) and rejects disablement with `403 MfaEnrollmentRequired` when tenant policy `Require2FA = true` leaves no passkey fallback.

---

## User vs Admin Auth Comparison

| Capability | Admin Auth (`/api/v1/auth/admin/*`) | User Auth (`/api/v1/auth/user/*`) |
|---|---|---|
| **Principal Table & Claims** | `identity.Admins` (`admin = "true"`, RBAC/ABAC via `IAdminPermissionCache`) | `identity.Users` (`admin = "false"`, user claims) |
| **Account Creation** | Admin-created / Tenant Signup (`AccountSetup`) | Self-registration (`/register`) + Email/Phone verify |
| **External SSO / OAuth** | Multi-tenant OIDC, OAuth2, SAML 2.0 + Sudo-gated `initiate-link` | Google, Facebook, Apple, Microsoft + `login/{provider}` |
| **Password Policy & Recovery** | `GET /password-policy` + 3-step `ResetGrantToken` -> `204` | `GET /password-policy` + OTP reset (`/reset-password`) |
| **In-Place Password Rotation** | `POST /admins/{id}/change-password` & `/force-change-password` | `POST /change-password` & `/force-change-password` |
| **JWT & Cookie Transport** | 30m default HS256 JWT + `{CookiePrefix}_refresh_token` + `scripe_iat_ms` | 30m default HS256 JWT + `{CookiePrefix}_refresh_token` + `scripe_iat_ms` |
| **MFA & Step-Up** | TOTP, WebAuthn Passkeys, `TwoFactorPendingToken`, Sudo (`X-Sudo-Token`) | TOTP, `TwoFactorPendingToken`, `Require2FA` disable guard |

---

## Related Features

- [Authentication](authentication.md) — Admin auth pipeline, JWT claims, session ceilings, and Frontend MVVM boundary
- [Profile Management](profile-management.md) — B2B Account Console & self-service password mutation
