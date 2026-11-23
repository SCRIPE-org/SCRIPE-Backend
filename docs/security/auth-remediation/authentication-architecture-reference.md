# SCRIPE Authentication & Password Lifecycle — Architecture Reference (Baseline & Target Contract)

**Status:** Baseline Draft (Current state verified at clean `development` base commits; Target sections represent approved governance contracts pending implementation and verification across workstreams)  
**Document Owner:** `pm-gate` (Senior PM & Business Governance Lead)  
**Branch:** `security/identity-auth-complete-hardening`  
**Companion Register:** [remediation-register.md](./remediation-register.md)

---

## 1. Purpose & Scope Boundaries

This reference defines the authoritative end-to-end authentication, password lifecycle, MFA/step-up, impersonation, federation, session management, and cross-client contracts across:
- **`SCRIPE-Backend`:** `Identity` module (`Admin` and `User` principals), `Core.Infrastructure` JWT/cookie middleware, `Communication` auth templates, and `Host/API` controllers & configuration.
- **`SCRIPE-Frontend`:** `modules/shared/auth/*`, `modules/shared/profile/core/*`, `modules/admin/identity/*`, `modules/admin/customization/tenant-settings`, `RouteGuard`, `proxy.ts`, and `api-factory.ts`.
- **`SCRIPE-Coach-App`:** `UserAuth` Flutter client (`AuthBloc`, `AuthApi`, `TokenVault`, `OfflineLease`, `AppDatabase`).
- **`SCRIPE-Dev-Tools` & `SCRIPE-Docs-Portal`:** `scripe arch-check`, `SECRET_REGISTRY`, and synchronized technical/API documentation.

---

## 2. Principal Taxonomy & Trust Boundaries

| Principal | Backing Aggregate | Authentication Channels | Key Target Parity Invariants |
|---|---|---|---|
| **Platform Admin** | `Admin` (`TenantId = null`) | Password + 2FA, Magic Link, Phone OTP, QR Approve, Passkey (FIDO2), OIDC/SAML | Uses `AdminAuthController` (`/api/v1/auth/admin/*`); subject to system defaults (`ISecurityPolicyService`); Sudo-gated sensitive operations. |
| **Tenant Admin** | `Admin` (`TenantId != null`) | Same as Platform Admin | Multi-workspace discovery supported; policy inherits recursively across `ParentTenantId` (depth <= 10 with cycle guard) and edition floors/ceilings (`Identity.*`). |
| **End User / Coach** | `User` (`TenantId != Guid.Empty`) | Password + 2FA (`TwoFactorPendingToken`), External OAuth/OIDC/SAML, Registration | Uses `UserAuthController` (`/api/v1/auth/user/*`); target adds `PasswordLastChanged`, `MustChangePassword` enforcement, `change-password`, `force-change-password`, `password-policy`, and account setup parity. |

### Impersonation & Step-Up Trust Boundaries (Target Invariants)
- **Privilege Ceiling (`ImpersonateAdminCommandHandler`):** Target admin MUST be active, activated (`IsAccountActivated`), unlocked, non-deleted, in an active non-suspended tenant; caller MUST dominate target across `IsSuperAdmin`, `Permissions`, `RestrictedFields`, AND `PermissionScopes` per permission; command requires Sudo step-up (`ISovereignSudoProtectedCommand`).
- **Impersonation Isolation:** While `_currentUser.IsImpersonating == true` (or `refreshToken.ImpersonatorAdminId != null`), password mutation (`ForceChangePassword`, `ChangeAdminPassword`), 2FA mutation (`Enable2FA`, `Disable2FA`, `RegenerateBackupCodes`), Passkey mutation (`RegisterPasskey`, `RemovePasskey`), Sudo verification, and OIDC/SAML session binding (`GetOidcIdentityQueryHandler`) MUST fail closed (`403 Forbidden` / `401 Unauthorized`).

---

## 3. Unified Login Pipeline & Authentication Stage Ordering

Every login path (Password, 2FA verify, Magic Link, Phone OTP, QR Login, Passkey FIDO2, OIDC/SAML) MUST execute through `ISecurityPolicyService` and `ISessionIssuerService` in strict non-bypassable order:

```text
[1. Primary Credential / Federated Proof / WebAuthn Assertion]
   │  (Normalized email .Trim().ToLowerInvariant(), .IgnoreQueryFilters() + explicit !IsDeleted/IsActive/IsAccountActivated/Tenant checks)
   │  (Lockout threshold & minutes read from ISecurityPolicyService, NOT static SecurityOptions)
   ▼
[2. Second Factor Gate (HybridMfaPolicy)]
   │  - WebAuthn UP + UV satisfied (Passkey AAL2+): mfaSatisfied = true (no redundant TOTP)
   │  - Otherwise if IsTwoFactorEnabled: issue single-use TwoFactorPendingToken (both Admin & User!), return Requires2FA = true (zero plaintext password retention)
   ▼
[3. Forced Password Change Gate (MustChangePassword / IsPasswordExpiredAsync)]
   │  - If MustChangePassword == true or password expired under effective PasswordExpiryDays:
   │    issue restricted JWT with claim mcp="true" (blocks standard API routes via MustChangePasswordMiddleware, rejects OIDC/SAML bridge)
   ▼
[4. Mandatory 2FA Enrollment Wall (MfaPolicy.Require2FA && !IsTwoFactorEnabled)]
   │  - Evaluated after MustChangePassword clears (prevents deadlock when Require2FA=true and temporary password requires rotation)
   │  - Issue restricted JWT with claim mfa_enroll="true" (allows only 2FA enrollment/confirm/logout endpoints until enrolled)
   ▼
[5. Full Authenticated Session (ISessionIssuerService)]
   - Enforces Identity.Session.TimeoutMinutes, Identity.Session.MaxConcurrent (prunes oldest), JwtOptions.ExpiryMinutes, RefreshToken AbsoluteExpiresAt ceiling
   - HttpOnly Refresh Cookie + CSRF double-submit + AccountRevocationCache (scripe_iat_ms)
```

---

## 4. Security Settings & Policy Precedence Contract (`ISecurityPolicyService`)

### 4.1 Baseline Fragmentation vs. Target Single Source of Truth
- **Verified Baseline:** Settings are split across `TenantSettings` (DB), `IdentityFeatureProvider` / `EditionSeeder` (unused at runtime), `SecurityOptions` (JSON with dead `OtpExpirationMinutes` / `SessionTimeoutMinutes`), and `VerificationSettings` (JSON). `AdminMaps`, `GetAccountSecurityQueryHandler`, and `GetAccountContextQueryHandler` hardcode `90` days; `TenantPasswordValidator` lacks lowercase, breached-password screening, `MaxLength`, and parent cycle guard; `PasswordHasher` raw BCrypt truncates inputs >72 UTF-8 bytes.
- **Target Precedence & Merge Rules:**
  1. **Tenant Inheritance:** Walk `Tenant.ParentTenantId` recursively up to `maxDepth = 10` with a `HashSet<Guid>` cycle guard.
  2. **Edition Entitlement Combination:**
     - `EffectiveMinLength = Math.Max(TenantSettings.PasswordMinLength, Edition(Identity.PasswordPolicy.MinLength))` (clamped `8..128`).
     - `EffectiveMaxAttempts = MinPositive(TenantSettings.LoginLockoutThreshold, Edition(Identity.Login.MaxAttempts))` (strictest ceiling wins when edition cap > 0).
     - `EffectiveRequire2FA = TenantSettings.Require2FA || EditionBool(Identity.Require2FA)`.
     - `EffectiveSessionPolicy`: Resolves `Identity.Session.TimeoutMinutes` and `Identity.Session.MaxConcurrent` (`-1` = unlimited) alongside `JwtOptions`.
  3. **Password Hashing & Long Passphrases (`PasswordHasher`):** Preserve 100% verification compatibility with existing `$2a$` / `$2b$` / `$2y$` BCrypt hashes while handling inputs >72 UTF-8 bytes without truncation (versioned pre-hash envelope, e.g., HMAC/SHA-256 or SHA-512 base64 pre-hash prior to BCrypt work factor 12) so `MaxLength = 128` passphrases remain fully distinguishable end-to-end.
  4. **Password Policy DTO (`PasswordPolicyDto`):** Exposed consistently via `GET /v1/customization/resolve`, `POST /api/v1/auth/admin/verify-reset-otp`, `GET /api/v1/account-setup/validate`, `GET /api/v1/account/security`, and `GET /api/v1/auth/user/password-policy`:
     - `minLength` (`int`)
     - `maxLength` (`128`)
     - `requireUppercase` (`bool`, default `true`)
     - `requireLowercase` (`bool`, default `false` — preserves passphrase usability unless enabled)
     - `requireNumber` (`bool`, default `true`)
     - `requireSpecial` (`bool`, default `false`)
     - `historyCount` (`int`, default `5`, range `0..24`)
     - `checkBreachedPasswords` (`bool`, default `true`)

---

## 5. Password Reset & Mutation Lifecycle Matrix (`IPasswordMutationService`)

| Flow | Endpoint | Auth / Credential Proof | Post-Mutation Session Action | Audit & Notifications |
|---|---|---|---|---|
| **1. Admin Request Reset** | `POST /api/v1/auth/admin/request-password-reset` | `[AllowAnonymous]`, `[EnableRateLimiting("password-reset")]` | **No tokens issued.** Uniform `202 Accepted` regardless of account existence or cooldown (`CRIT-03`). Magic-link uses `FindByEmailAcrossTenantsAsync` + `ITenantUrlResolver` + `#token=...` fragment (`PasswordResetToken` entity, dynamic TTL, no phantom `OtpCode`). | Email (`PasswordReset` / `PasswordResetMagicLink`) with dynamic `ExpiresInMinutes` |
| **2. Admin Verify Reset Credential** | `POST /api/v1/auth/admin/verify-reset-otp` | `[AllowAnonymous]`, `[EnableRateLimiting("password-reset")]` | Verifies OTP (non-consuming peek, max 5 attempts) or `PasswordResetToken` (max 5 failed attempts). Issues short-lived single-use `ResetGrantToken` scoped to `(NormalizedEmail, AllowedTenantIds[], Method)`. Returns `{ workspaces, passwordPolicy, resetGrantToken }`. | None (read/grant step) |
| **3. Admin Complete Reset** | `POST /api/v1/auth/admin/reset-password` | `[AllowAnonymous]`, `[EnableRateLimiting("password-reset")]` | **LOGIN AGAIN (Never Auto-Login).** Validates policy + history **BEFORE** atomic credential consumption (`ExecuteUpdateAsync` inside transaction — `422` never burns OTP/grant). Honors `TenantIds[]` subset of `AllowedTenantIds` on **both** `otp` and `magic-link`. Clears `MustChangePassword` & lockout; revokes ALL refresh tokens + `MarkRevokedAsync`. FE purges client state before `/login?reset=success`. | `AuditEventTypes.PasswordReset` + Email `"PasswordChanged"` |
| **4. User Request & Complete Reset** | `POST /api/v1/auth/user/request-password-reset` & `reset-password` | `[AllowAnonymous]`, `[EnableRateLimiting("password-reset")]` | **LOGIN AGAIN (Never Auto-Login).** Uniform `202 Accepted` on request. Peek -> policy/history check -> atomic OTP consumption -> clear `User.MustChangePassword` & lockout -> update `User.PasswordLastChanged` -> revoke all user sessions + `MarkRevokedAsync`. | `AuditEventTypes.PasswordReset` + Email `"PasswordChanged"` |
| **5. Forced Password Change (`mcp=true`)** | `POST /api/v1/auth/admin/force-change-password` & `POST /api/v1/auth/user/force-change-password` | `[AdminOnly]` / `[UserOnly]` (`!IsImpersonating` mandatory!) | **STAY LOGGED IN (In-Place Rotation).** Capture `revokedAt = await MarkRevokedAsync(...)`; revoke prior refresh tokens; issue new refresh token & JWT at `revokedAt.AddMilliseconds(5)` (`scripe_iat_ms > cutoff` deterministic); evaluate `Require2FA` enrollment wall next. | `AuditEventTypes.PasswordChanged` + Email `"PasswordChanged"` |
| **6. Authenticated Self Change** | `POST /api/v1/admins/{id}/change-password` & `POST /api/v1/auth/user/change-password` | `[AdminOnly]` / `[UserOnly]` (`id == _currentUser.Id`, `!IsImpersonating`) | **STAY LOGGED IN (In-Place Rotation) + Revoke Other Sessions.** Verify `CurrentPassword` + replay-protected TOTP or backup code (with tenant lockout counter); validate policy + history; rotate current session in-place (`revokedAt + 5ms`) and revoke all OTHER sessions. | `AuditEventTypes.PasswordChanged` + Email `"PasswordChanged"` + In-App Alert |
| **7. Super-Admin Password Reset** | `POST /api/v1/admins/{id}/reset-password` | `[AdminOnly]`, `[PermissionRequired("admins.reset_password")]`, Feature Gate | **TARGET MUST LOGIN AGAIN.** Resolve policy from `target.TenantId ?? target.AdminRoles...TenantId`. Set `MustChangePassword = true`, clear lockout, revoke all target sessions + `MarkRevokedAsync`. | `AuditEventTypes.PasswordReset` + Email `"PasswordChanged"` |
| **8. Account Setup Activation** | `GET /api/v1/account-setup/validate` & `POST /api/v1/account-setup/activate` | `[AllowAnonymous]`, `[EnableRateLimiting("password-reset")]` / `"Login"` | **LOGIN AGAIN.** `validate` encrypts `TenantId` and blanks PII on invalid/expired/activated tokens. `activate` caps failed token attempts (max 5), enforces policy/history, returns `422` on validation failure. | `AuditEventTypes.AccountActivated` (and `PasswordChanged` if applicable) |
| **9. Signup & User Registration** | `POST /api/v1/auth/signup/register` & `POST /api/v1/auth/user/register` | `[AllowAnonymous]`, `[EnableRateLimiting]` | Enforces `ISecurityPolicyService` / `ITenantPasswordValidator` (and breached password check) before hashing; signup email verification uses dedicated `SignupSecurity:HmacKey` (never `Jwt:Secret`). | Signup / registration audit log |

---

## 6. Cross-Client Parity Contracts (`SCRIPE-Frontend` & `SCRIPE-Coach-App`)

1. **Unified Frontend Password & Reset UX:**
   - Remove `/forgot-password` and `/reset-password` from `RouteGuard` `STANDARD_AUTH_PAGES` auto-redirect.
   - Consolidate `useForgotPasswordViewModel` and `useResetPasswordViewModel` (plus `WorkspacesStep`, `NewPasswordStep`, `SuccessStep`) preserving `?_tenant=`, `?redirect=` (via `redirect-safety.ts`), and `?email=`.
   - Extract reset credentials via URL fragment `#token=...` (supporting legacy query fallback) and immediately strip via `window.history.replaceState`.
   - Replace all 5 password inputs and 4 strength meters with ONE shared `<PasswordWithPolicyField>` + `<PasswordPolicyChecklist>` over `@core/ui/password-input`, and standardize OTP inputs onto `@core/ui/otp-input-field`.
   - Eliminate `sessionStorage["dev_access_token"]`, drop unused `access_token` from OIDC consent HTML form, bind 401 refresh/logout handlers on every `api-factory.ts` module client, enforce strict TypeScript builds (`ignoreBuildErrors` removed) + Next.js security headers, and remove `"auth"` from `arch-check` `UTILITY_CATEGORIES`.
2. **Unified Mobile (`SCRIPE-Coach-App`):**
   - Migrate `Requires2FA` state from `(username, password)` to `(twoFactorPendingToken)` redeemed via `POST /api/v1/auth/user/2fa/verify`.
   - Support forgot/reset password, authenticated `change-password`, `MustChangePassword` (`force-change-password`), and dynamic `GET /api/v1/auth/user/password-policy`.
   - Ensure `AppDatabase` re-opens cleanly after `PurgeService.purge()`, protect unsynced offline data prior to purge, and enforce bounded/configurable `OfflineLease` TTL.

---

## 7. Finalization Sign-Off Ledger *(Populated Upon Full Verification)*

| Sign-Off Gate | Owner | Status | Notes |
|---|---|---|---|
| 59-Finding Register & Baseline Reference | `@pm-gate` | Complete (Baseline) | Final details to be updated post-implementation |
| OWASP ASVS 5.0.0 Matrix & Threat Model | `@sec-architect` | `In Progress` | Pending initial security architecture & final independent review |
| Backend Policy, Recovery, Schema & Session Implementation | `@be-policy`, `@be-session`, `@be-reviewer` | `In Progress` | Multi-DB migrations + unit/integration suites pending |
| Frontend, Mobile, CLI & Docs Portal Remediation | `@fe-auth`, `@mobile-coach`, `@devtools-docs`, `@qa-e2e` | `Not Started` | Queued after backend contracts stabilize |
