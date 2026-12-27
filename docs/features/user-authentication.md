# CustomerAccount Authentication

> Customer registration, login, external provider federation, HMAC OTP verification, no-auto-login password recovery, in-place password rotation, and Hybrid MFA.

---

## Overview

`CustomerAccountAuthController` handles customer credentials under `/api/v1/auth/customer-account`. Customer sessions use `identity.CustomerAccounts` and the `CustomerAccountOnly` policy. Get the signed-in customer's profile with `GET /api/v1/customer-accounts/current`. Operational Users have a separate [authentication API](authentication.md).

---

## API Endpoints (`/api/v1/auth/customer-account`)

### Core Session & Password Parity (`/api/v1/auth/customer-account`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/customer-account/login` | ❌ | CustomerAccount login (`TokenResponse` or `TwoFactorPendingToken` challenge) |
| `POST` | `/api/v1/auth/customer-account/login/{provider}` | ❌ | Authenticate via Google, Facebook, Apple, Microsoft, or tenant IdP |
| `POST` | `/api/v1/auth/customer-account/register` | ❌ | Self-registration scoped by tenant (`TokenResponse` + verification OTP) |
| `POST` | `/api/v1/auth/customer-account/refresh` | ❌ | Rotate HttpOnly `{CookiePrefix}_refresh_token` cookie / token (`token-refresh` limiter) |
| `POST` | `/api/v1/auth/customer-account/logout` | ❌ | `[AllowAnonymous]` (`token-refresh`) Revoke refresh token & clear session cookies (`204 No Content`) |
| `POST` | `/api/v1/auth/customer-account/change-password` | ✅ | Change password (`mutation-api`), revoke siblings & return rotated `200 OK TokenResponse` |
| `POST` | `/api/v1/auth/customer-account/force-change-password` | ✅ | Complete mandatory rotation (`mcp=true`, `per-user`) & reissue `TokenResponse` |

### Verification & Recovery

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/customer-account/verify-email` | ❌ | Verify email using 6-digit HMAC-verified OTP |
| `POST` | `/api/v1/auth/customer-account/verify-phone` | ❌ | Verify phone number using 6-digit HMAC-verified OTP |
| `POST` | `/api/v1/auth/customer-account/send-email-verification` | ❌ | Send email OTP (`resend-email-verification` alias; `otp` limiter) |
| `POST` | `/api/v1/auth/customer-account/send-phone-verification` | ❌ | Send SMS OTP (`resend-phone-verification` alias; `phone-otp-send` limiter) |
| `GET` | `/api/v1/auth/customer-account/password-policy` | ❌ | `[AllowAnonymous]` Retrieve tenant-aware password complexity rules |
| `POST` | `/api/v1/auth/customer-account/request-password-reset` | ❌ | Request password reset OTP (`password-reset` limiter: `5/15m`) |
| `POST` | `/api/v1/auth/customer-account/reset-password` | ❌ | Verify OTP, enforce `$s2$`/`PasswordHistory`/denylist, revoke all sessions |

### Two-Factor Auth & External Logins

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/v1/auth/customer-account/2fa/enable` | ✅ | Generate a provisioning QR code, manual key and backup codes |
| `POST` | `/api/v1/auth/customer-account/2fa/confirm` | ✅ | Confirm the TOTP code and refresh the session (`refreshRequired: true`) |
| `POST` | `/api/v1/auth/customer-account/2fa/verify` | ❌ | Complete login with `password + code` or single-use `twoFactorPendingToken` |
| `POST` | `/api/v1/auth/customer-account/2fa/disable` | ✅ | Disable 2FA (`password + twoFactorCode`, fail-closed `ITfaService`, blocked if `Require2FA` without passkey) |
| `GET` | `/api/v1/auth/customer-account/external-logins` | ✅ | List linked external identity providers |
| `POST` | `/api/v1/auth/customer-account/external-logins/link` | ✅ | **Removed (`410 Gone`)** — direct linking retired in favor of provider sign-in flow |
| `DELETE` | `/api/v1/auth/customer-account/external-logins/{externalLoginId}` | ✅ | Unlink external identity provider (prevents lockout of last credential) |

---

## Backend Implementation

### Verification & HMAC OTP Security (`OtpService`)

- All 6-digit OTPs in `identity.OtpCodes` are persisted as **keyed HMAC-SHA256 verifiers** signed with `Verification:VerifierKey` (minimum 32 chars required; zero plaintext or BCrypt OTP storage).
- Default expiration is `10 minutes` (`30 minutes` for password reset in `appsettings.Production.json`), capped at `5` failed verification attempts (`MaxVerificationAttempts = 5`).

### Password Policy, History & Session Continuity

- Self-registration, `/reset-password`, `/change-password`, and `/force-change-password` all validate against `ITenantPasswordValidator`, `8,616`-entry `BreachedPasswordChecker`, and `PasswordHistory` (default 5 previous hashes, up to 24), then persist a `$s2$` SHA-256 Base64 pre-hash + BCrypt (work factor 12) digest.
- Failed login and 2FA attempts lock customer accounts at `5` attempts for `15 minutes` via `TenantSettings` and `TwoFactorAttemptLockHelper`.
- Authenticated `/change-password` and `/force-change-password` revoke sibling sessions, rotate the active refresh token in place via `CookieAuthMiddleware`, stamp `MarkRevokedAsync` (+5ms cutoff), and return an updated `TokenResponse`.

### Hybrid MFA & Mandatory Enrollment Parity

- `CustomerAccountAuthController` enforces `HybridMfaPolicy` with `TwoFactorPendingToken` (`5m` single-use ticket) and `RequireMfaEnrollment` (`mfa_enroll=true`) ordered strictly after `MustChangePassword` (`mcp=true`).
- `DisableCustomerAccount2FACommandHandler` requires self-service authentication (`currentPassword` + TOTP or backup code via fail-closed `ITfaService`) and rejects disablement with `403 MfaEnrollmentRequired` when tenant policy `Require2FA = true` leaves no passkey fallback.

---

## Account families

| Capability | Operational User | CustomerAccount |
|---|---|---|
| Authentication route | `/api/v1/auth/user/*` | `/api/v1/auth/customer-account/*` |
| Identity table | `identity.Users` | `identity.CustomerAccounts` |
| Signed claims | `principal_type="user"` and `operational_user="true"` | `principal_type="customer_account"` and `operational_user="false"` |
| Protected profile | `GET /api/v1/auth/user/principal` | `GET /api/v1/customer-accounts/current` |
| Account creation | Provisioning or workspace signup | `POST /api/v1/auth/customer-account/register` and email or phone verification |
| External sign-in | OIDC, OAuth2 and SAML | `POST /api/v1/auth/customer-account/login/{provider}` |
| Recovery | Request reset, verify OTP, exchange `ResetGrantToken` | Request reset and verify OTP at reset |
| Password change | `POST /api/v1/users/{id}/change-password` | `POST /api/v1/auth/customer-account/change-password` |
| Forced password change | `POST /api/v1/auth/user/force-change-password` | `POST /api/v1/auth/customer-account/force-change-password` |

Session validation rejects missing, repeated or conflicting family claims. CustomerAccount tokens cannot carry an impersonation claim.

---

## Related Features

- [Operational User authentication](authentication.md) covers login, JWT claims and session limits.
- [Profile management](profile-management.md) covers the operational Account Console.
