# SCRIPE Authentication & Password Lifecycle — Implemented Architecture Reference

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Status:** `Verified Implemented & Approved for Track 1 Closure (GO)`  
**Document Owner:** `pm-gate` (Senior PM & Business Governance Lead)  
**Branch:** `security/identity-auth-complete-hardening`  
**Verified Commits:**  
- **Root (`SCRIPE`):** `f8ef93b` + synced `AGENTS.md:128` & `.agents/skills/scripe-security-{audit,crypto}/SKILL.md`  
- **`SCRIPE-Backend`:** `366549467` *(plus Track 1 certification docs in `docs/security/auth-remediation/`)*  
- **`SCRIPE-Frontend`:** `4a81c5a7f` *(UI/app `35822b3bb` + Playwright E2E spec `4a81c5a7f`)*  
- **`SCRIPE-Coach-App`:** `a51a129` | **`SCRIPE-Dev-Tools`:** `e838fe5` | **`SCRIPE-Docs-Portal`:** `b546511`  

**Companion Certification Deliverables (`SCRIPE-Backend/docs/security/auth-remediation/`):**  
- **Deliverable A:** [remediation-register.md](./remediation-register.md) (59-Finding Register & Traceability Matrix)  
- **Deliverable C:** [owasp-asvs-5-compliance-matrix.md](./owasp-asvs-5-compliance-matrix.md) (OWASP ASVS 5.0.0 & NIST SP 800-63B-4 Matrix)  
- **Deliverable D:** [auth-security-threat-model.md](./auth-security-threat-model.md) (STRIDE & DREAD Threat Model)  
- **Deliverable E:** [test-and-verification-report.md](./test-and-verification-report.md) (Tests, Arch-Check & `5/5` Playwright E2E)  
- **Deliverable F:** [ux-and-mobile-verification.md](./ux-and-mobile-verification.md) (UI/UX, A11y, RTL & `12/12` PNG Inspection)  
- **Deliverable G:** [database-and-migration-report.md](./database-and-migration-report.md) (Multi-DB Migrations & `2x` Seeding Parity)  
- **Deliverable H:** [independent-security-review.md](./independent-security-review.md) (`APPROVED FOR TRACK 1 CLOSURE`)  

---

## 1. Purpose & Subsystem Scope Boundaries

This reference documents the **implemented and verified** end-to-end authentication, password lifecycle, MFA/Sudo step-up, impersonation isolation, OIDC/SAML federation, session management, multi-DB schema, and cross-client security contracts across:
- **`SCRIPE-Backend` (`366549467`):** `Identity` module (`Admin` and `User` principals), `Core.Infrastructure` JWT/cookie/revocation services (`AuthCookiePolicy`), `Communication` bilingual templates & OTP log redaction, and `Host/API` controllers, middleware (`CookieAuthMiddleware`, `MustChangePasswordMiddleware`, `RequireMfaEnrollmentMiddleware`), and production configuration.
- **`SCRIPE-Frontend` (`4a81c5a7f`):** `modules/shared/auth/*` (unified `PasswordRecoveryView`, `signin`, `signup`, `account-setup`, `core`), `modules/shared/profile/core/*` (`AccountSecurityView`, `ProfileService`), `modules/admin/identity/*`, `modules/admin/customization/tenant-settings`, `RouteGuard`, `proxy.ts`, `api-factory.ts`, `useAppStore`, `@core/ui/*`, and `next.config.ts`.
- **`SCRIPE-Coach-App` (`a51a129`):** Flutter `AuthBloc`, `AuthApi`, `TokenVault`, `OfflineLease`, `OutboxRepository`, `DatabaseManager`, `AppDatabase`, and password policy/recovery/change BLoCs (`429/429` tests).
- **`SCRIPE-Dev-Tools` (`e838fe5`) & `SCRIPE-Docs-Portal` (`b546511`):** `scripe arch-check` (`BE-037`..`BE-039`, `FE-034`, `BE-036`), `SECRET_REGISTRY`, synced rules, 7-language feature/API docs, and 5 Story-enabled Archify v3.3.0 boards in `/archify`.

*(Unrelated concurrent Field-Level Security working-tree modifications in `SCRIPE-Backend` and `SCRIPE-Frontend` sit strictly outside Track 1 scope and were kept isolated throughout all Track 1 commits and tests.)*

---

## 2. Principal Taxonomy, Pre-Auth Lookup Discipline & Impersonation Boundaries

| Principal | Backing Aggregate | Authentication Channels | Verified Security Invariants |
|---|---|---|---|
| **Platform Admin** | `Admin` (`TenantId = null`) | Password + TOTP 2FA, Magic Link, Phone OTP, QR Approve, Passkey (FIDO2 UP+UV), OIDC/SAML | Uses `AdminAuthController` (`/api/v1/auth/admin/*`); system defaults via `ISecurityPolicyService`; `[AdminOnly]` enforced on QR `approve`/`reject`; Sudo step-up required on privileged mutations. |
| **Tenant Admin** | `Admin` (`TenantId != null`) | Same as Platform Admin | Multi-workspace email discovery via `.IgnoreQueryFilters()` with explicit eligibility filters; recursive `ParentTenantId` inheritance (`maxDepth = 10`, cycle `HashSet<Guid>`) combined with Edition entitlements (`Identity.*`). |
| **End User / Coach** | `User` (`TenantId != Guid.Empty`) | Password + `TwoFactorPendingToken` 2FA, External OAuth/OIDC/SAML, Self-Registration | Uses `UserAuthController` (`/api/v1/auth/user/*`); full parity with `User.PasswordLastChanged`, `MustChangePassword` (`mcp=true`), `Require2FA` (`mfa_enroll=true`), `change-password`, `force-change-password`, `password-policy`, `[AllowAnonymous]` logout, and `LogLoginAttemptAsync`. |

### Pre-Auth Lookup & Encryption Rules
- **Normalized Email Discipline:** All `AdminRepository`, `UserRepository`, `OtpCodeRepository`, `PasswordResetTokenRepository`, and `OtpService` queries normalize email via `.Trim().ToLowerInvariant()` for case-sensitive PostgreSQL/Oracle collation safety.
- **`.IgnoreQueryFilters()` Eligibility Predicates (`BE-039`):** Anonymous login, discovery, and password-recovery queries explicitly require `!IsDeleted && IsActive && IsAccountActivated && (Tenant == null || (Tenant.IsActive && !Tenant.IsSuspended && !Tenant.IsDeleted))`.
- **Fail-Closed ID Parsing (`BE-037`):** External encrypted IDs (`tenantId`, setup tokens, admin IDs) reject undecryptable values with `422 InvalidId` via `IIdEncryptionService` (no raw `Guid.TryParse` fallback).

### Impersonation & Privilege Ceilings
- **Dominance & Eligibility (`ImpersonateAdminCommandHandler`):** Requires `ISovereignSudoProtectedCommand` Sudo step-up, verified active/activated/unlocked target admin & active/non-suspended tenant, and strict dominance across `IsSuperAdmin`, `Permissions`, `RestrictedFields`, AND **`PermissionScopes`** per permission (`all_tenants/all/global > hierarchy > own_tenant > own`).
- **Impersonation Isolation:** Whenever `_currentUser.IsImpersonating` is true (or `RefreshToken.ImpersonatorAdminId != null`), `ForceChangePassword`, `ChangeAdminPassword`, `Enable2FA`, `Disable2FA`, `RegenerateBackupCodes`, Passkey mutations, `SudoService`, `IPasswordMutationService`, and `GetOidcIdentityQueryHandler` fail closed (`403 Forbidden` / `401 Unauthorized`).

---

## 3. Implemented Authentication Pipeline & Middleware Order

Every authentication channel routes through `ISecurityPolicyService` and `ISessionIssuerService` in deterministic order (`Authentication Sequence 1 -> 5` + ASP.NET Core `MiddlewarePipeline` order):

```text
[1. Primary Credential / Federated Proof / WebAuthn Assertion]
    │  • Normalized .Trim().ToLowerInvariant() + .IgnoreQueryFilters() eligibility checks
    │  • AccountLockoutRecordingHelper enforces dynamic LockoutPolicy + formats numeric {minutes}
    │  • PasswordHasher verifies "$s2$" (SHA-256 Base64 + BCrypt wf 12) or legacy "$2a$/$2b$/$2y$"
    ▼
[2. Second Factor Gate (HybridMfaPolicy)]
    │  • WebAuthn UP + UV verified (Passkey AAL2+): mfaSatisfied = true (no redundant TOTP)
    │  • Else if IsTwoFactorEnabled: issue single-use 5m TwoFactorPendingToken (both Admin & User!)
    │    with zero JWT/refresh issuance and zero plaintext password storage
    ▼
[3. Forced Password Change Gate (MustChangePassword || IsPasswordExpiredAsync)]
    │  • Evaluates before Require2FA to avoid onboarding/reset deadlocks
    │  • Issues restricted JWT with claim "mcp": "true"
    │  • MustChangePasswordMiddleware blocks protected routes (403) while whitelisting
    │    /force-change-password, /change-password, /principal, /refresh, /logout, /revoke,
    │    /password-policy, /customization/resolve, /health, and /hubs/*
    ▼
[4. Mandatory 2FA Enrollment Wall (MfaPolicy.Require2FA && !IsTwoFactorEnabled && !hasActivePasskey)]
    │  • Evaluated immediately after mcp=false (including upon ForceChangePassword completion)
    │  • Issues restricted JWT with claim "mfa_enroll": "true"
    │  • RequireMfaEnrollmentMiddleware blocks general routes (403 MFA_ENROLLMENT_REQUIRED) while
    │    allowing /2fa/enable|confirm, /passkeys/registration/*, /auth/sudo/*, session lifecycle,
    │    and GET bootstrap routes (/principal, /account/security, /passkeys, /2fa/status, /password-policy)
    ▼
[5. Full Authenticated Session (ISessionIssuerService)]
    • Issues lean HS256 JWT (AccessTokenResult with scripe_iat_ms, jti, imp, mcp, mfa_enroll)
    • Enforces Identity.Session.TimeoutMinutes, MaxConcurrent eviction (oldest pruned),
      RefreshToken AbsoluteExpiresAt ceiling, BrandingSettings {CookiePrefix}_refresh_token cookie,
      __Host-XSRF-TOKEN CSRF, TrustedCidrEnforcementMiddleware, & AccountRevocationCache
```

---

## 4. Security Policy Engine, Password Hashing (`$s2$`) & Breached Screening

### 4.1 `ISecurityPolicyService` Resolution & Precedence
1. **Tenant Inheritance:** Walks `Tenant.ParentTenantId` up to `maxDepth = 10` using a visited `HashSet<Guid>` cycle guard to obtain effective `TenantSettings` defaults (`MinLength = 8`, `RequireUppercase = true`, `RequireLowercase = false`, `RequireNumber = true`, `RequireSpecial = false`, `PasswordExpiryDays = null`, `PasswordHistoryCount = 5` in `0..24`, `CheckBreachedPasswords = true`, `LoginLockoutThreshold = 5`, `LoginLockoutMinutes = 15`).
2. **Edition Entitlement Reconciliation (`IFeatureChecker`):**
   - `EffectiveMinLength = Math.Clamp(Math.Max(settingsMinLength, editionMinLength), 8, 128)`.
   - `EffectiveMaxAttempts = MinPositive(settingsMaxAttempts, editionMaxAttempts)` (strictest positive ceiling wins; e.g., AHLY Enterprise `editionMaxAttempts = 3` tightens `TenantSettings = 5`).
   - `EffectiveRequire2FA = settings.Require2FA || editionRequire2FA` (evaluated via OR floor across parent/edition hierarchy).
   - `EffectiveSessionPolicy` reconciles `Identity.Session.TimeoutMinutes` & `Identity.Session.MaxConcurrent` (`-1` = unlimited) with `JwtOptions`.
3. **Standardized `PasswordPolicyDto` Contract (9 Verified Fields):**
   Exposed via `GET /v1/customization/resolve`, `POST /api/v1/auth/admin/verify-reset-otp`, `GET /api/v1/account-setup/validate`, `GET /api/v1/account/security`, `GET /api/v1/auth/admin/password-policy`, and `GET /api/v1/auth/user/password-policy`:
   `minLength`, `maxLength` (`128`), `requireUppercase`, `requireLowercase`, `requireDigit`, `requireSpecial`, `expiryDays` (`int?`), `historyCount` (`int`), `checkBreachedPasswords` (`bool`).

### 4.2 Credential Storage, Validation & Denylist (`PasswordHasher` + `BreachedPasswordChecker`)
- **`PasswordHasher.cs` (`$s2$`):** Computes `SHA-256` over UTF-8 bytes of the exact untrimmed passphrase, Base64-encodes the 32-byte digest into a 44-character ASCII string (eliminating BCrypt's 72-byte / embedded NUL truncation), and hashes via `BCrypt.Net.BCrypt` (`WorkFactor = 12`) under prefix `$s2$`. Legacy `$2a$`/`$2b$`/`$2y$` hashes remain 100% verifiable for seamless migration.
- **`TenantPasswordValidator` & `BreachedPasswordChecker`:** Permits arbitrary spaces and Unicode printable characters, rejects inputs matching an embedded NFKC-normalized breached denylist (`breached-passwords.txt`: `8,626` raw lines), single-character repetition (`len >= 4`), or context tokens (username, email local-part, names, tenant code/name, `"scripe"`).
- **`PasswordHistory` Table:** Persists `(PrincipalType, PrincipalId, PasswordHash, RecordedAtUtc)` and blocks reuse of current + last `N` passwords (`0..24`, default `5`) inside `IPasswordMutationService`.

---

## 5. Session Lifetimes, Revocation, Cookies & Multi-DB Schema

### 5.1 Token Lifetimes & Deterministic Revocation
- **Access JWT (`JwtOptions`):** Default `ExpiryMinutes = 30` (reconciled with effective `SessionPolicy.TimeoutMinutes` when configured > 0), stamped with `jti` and `scripe_iat_ms`. `OnTokenValidated` verifies `IAccountRevocationCache` (`scripe_iat_ms > revokedAt + 5ms` fail-closed on cache outage), Redis `jti` denylist, impersonator revocation (`imp`), and live DB active/tenant status.
- **`RefreshToken` Ceilings (`SessionIssuerService.PolicyHelpers.cs`):**
  - Standard non-persistent (`StaySignedIn = false`): rolling `SessionTimeoutMinutes` fallback **`24h`**, capped at `AbsoluteExpiresAt = +24h`.
  - Persistent (`StaySignedIn = true`): rolling `RefreshExpiryDays` (default **`7d`**), capped at `AbsoluteExpiresAt = Max(RefreshExpiryDays * 4, 30) days`.
  - Impersonation sessions: non-extendable **`8h`** hard cap (`AbsoluteExpiresAt`).
  - `RefreshToken.Token` and `ReplacedByToken` are hashed automatically on `IdentityDbContext.SaveChangesAsync` using lowercase SHA-256 hex digest.
- **Deterministic Cutoff Offset:** Credential-changing handlers capture `revokedAt = await _revocationCache.MarkRevokedAsync(...)` and stamp replacement JWT & `RefreshToken` rows at `revokedAt.AddMilliseconds(5)` so immediate authenticated requests never suffer same-millisecond self-revocation.

### 5.2 Dynamic Cookies, Rate Limiting & Host Hardening
- **`AuthCookiePolicy` + `BrandingSettings`:** `CookieAuthMiddleware`, `AdminAuthController`, `UserAuthController`, `AdminsController`, and `AccountController` share `AuthCookiePolicy` for dynamic `{CookiePrefix}_refresh_token` (`scripe_refresh_token` / `scr_refresh_token`), `scr.oidc.session`, and `scripe_sudo_token` issuance (`HttpOnly`, `SameSite=None; Secure` in Prod & `*.localhost`, `SameSite=Lax` in bare `localhost` Dev) and eviction. `CookieAuthMiddleware` covers `/login`, `/refresh`, `/force-change-password`, `/api/(?:v\d+/)?admins/[^/]+/change-password`, `/auth/user/change-password`, `/impersonate`, `/stop-impersonation`, and `/logout`.
- **Per-Endpoint `"password-reset"` Rate Limiter (`RateLimitingConfiguration.cs`):** Partitions by `password-reset:{normalizedPath}:{clientIp}` (`PasswordResetLimit = 5 / 15m`) so one legitimate recovery session across `request-password-reset`, `verify-reset-otp`, `422` retry, and `reset-password` does not collide into false `429` throttling while capping brute force per endpoint per IP.
- **Production Config (`appsettings.Production.json`):** `AllowedHosts` stripped of `localhost;127.0.0.1` (`api.scripe.org;scripe-backend.onrender.com`), Vercel preview URL removed from `Cors:AllowedOrigins`, dead `SecurityOptions` keys removed, `CookieAuthOptions` & `OidcSession` lifetimes config-bound, and `SecretValidationExtensions` fail-closed on `Jwt:Secret`, `Verification:VerifierKey`, `SignupSecurity:HmacKey`, `Csrf:Secret`, `IdEncryption:Key`, and `Security:SudoSigningKey`.

### 5.3 Multi-Database Schema (`AddUnifiedAuthSecurityPoliciesAndResetGrants`)
Applied cleanly across all 3 EF Core providers (`PostgreSql`: `20261123110610`, `SqlServer`: `20261123110601`, `Oracle`: `20261123110605`; live `SCRIPE_UAT`: `19` schemas, `62/62` migrations Applied):
- `identity.tenant_settings`: added `check_breached_passwords` (`bool`, default `true`), `password_history_count` (`int`, default `5`), `password_require_lowercase` (`bool`, default `false`).
- `identity.password_histories`: tracks `(id, principal_type, principal_id, password_hash, recorded_at_utc, audit cols)` with index `IX_PwdHist_Principal_RecAt`.
- `identity.password_reset_tokens`: tracks `(id, normalized_email, token_hash [UNIQUE], purpose, scoped_tenant_id, allowed_tenant_ids_json, source_credential_id, expires_at, failed_attempts, is_consumed, consumed_at)` with `MaxVerificationAttempts = 5`.
- Parity columns: `users.password_last_changed`, `admins.account_setup_token_failed_attempts`, `refresh_tokens.absolute_expires_at`, and phone verification normalization parity.

---

## 6. Implemented Password Reset & Mutation Lifecycle Matrix

| Flow | Endpoint | Auth / Limiter | Verified Session, Atomic Burn & Notification Behavior |
|---|---|---|---|
| **1. Admin Request Reset** | `POST /api/v1/auth/admin/request-password-reset` | `[AllowAnonymous]`, `"password-reset"` (`5/15m` per endpoint+IP) | Uniform `202 Accepted { sent: true, message: null, retryAfterSeconds: null }` regardless of account existence or cooldown (`CRIT-03`). Magic-link queries `FindByEmailAcrossTenantsAsync`, uses `ITenantUrlResolver`, writes `PasswordResetToken` (`#token=` fragment, dynamic `PasswordResetExpirationMinutes`), and generates zero phantom `OtpCode`. |
| **2. Admin Verify Reset Credential** | `POST /api/v1/auth/admin/verify-reset-otp` | `[AllowAnonymous]`, `"password-reset"` | Non-consuming OTP peek (keyed HMAC-SHA256 `OtpService`, max 5 tries) or `PasswordResetToken` verification (max 5 tries). Mints single-use `ResetGrantToken` (`AllowedTenantIdsJson`) and returns `{ workspaces, passwordPolicy, resetGrantToken }`. |
| **3. Admin Complete Reset** | `POST /api/v1/auth/admin/reset-password` | `[AllowAnonymous]`, `"password-reset"` | **Re-login required (`204 No Content`, NO auto-login).** Runs `IPasswordMutationService` (policy + history + denylist) **BEFORE** atomic single-transaction `ExecuteUpdateAsync` consume (`422` never burns OTP/grant). Validates `TenantIds[]` subset on both OTP & magic-link; clears lockout & `MustChangePassword`; revokes all refresh tokens + `MarkRevokedAsync`; logs `AuditEventTypes.PasswordReset`; sends `"PasswordChanged"`. |
| **4. User Recovery** | `POST /api/v1/auth/user/request-password-reset` & `reset-password` | `[AllowAnonymous]`, `"password-reset"` | Uniform `202 Accepted` on request. Peek -> policy/history -> atomic OTP consume -> clears `User.MustChangePassword` & lockout -> updates `User.PasswordLastChanged` -> revokes all user sessions + `MarkRevokedAsync` -> `AuditEventTypes.PasswordReset` + `"PasswordChanged"` email. |
| **5. Forced Password Change (`mcp=true`)** | `POST /api/v1/auth/admin/force-change-password` & `POST /api/v1/auth/user/force-change-password` | `[AdminOnly]` / `[UserOnly]`, `!IsImpersonating` | **In-place rotation (`200 OK TokenResponse`).** Validates `IPasswordMutationService`, revokes prior tokens + `MarkRevokedAsync` (`revokedAt + 5ms` new tokens), logs `AuditEventTypes.PasswordChanged` + email alert, and evaluates `Require2FA` -> `mfa_enroll=true` if enrollment needed. |
| **6. Authenticated Self Change** | `POST /api/v1/admins/{id}/change-password` & `POST /api/v1/auth/user/change-password` | Self-service (`id == CurrentUser.Id`), `!IsImpersonating` | **In-place rotation (`200 OK TokenResponse`) + revoke sibling sessions.** Verifies `CurrentPassword` + mandatory replay-protected TOTP or backup code when 2FA enabled (with `TwoFactorAttemptLockHelper` lockout), validates policy/history, rotates current session (`revokedAt + 5ms`) + `{CookiePrefix}_refresh_token` cookie, revokes all *other* sessions, logs `PasswordChanged` + alert. |
| **7. Admin-Initiated Reset / Manual Setup** | `POST /api/v1/admins/{id}/reset-password` & `manual-setup` | `[AdminOnly]`, `[PermissionRequired]`, Feature Gate | Resolves policy via `target.TenantId ?? target.AdminRoles...TenantId`. Sets `MustChangePassword = true`, clears lockout, revokes all target sessions + `MarkRevokedAsync`, logs `PasswordReset`. |
| **8. Account Setup Activation** | `GET /api/v1/account-setup/validate` & `POST /api/v1/account-setup/activate` | `[AllowAnonymous]` | `validate` returns encrypted `TenantId`, clears PII/policy if invalid/expired/activated; `activate` enforces 5-attempt cap, policy/history (`422` validation envelope), & logs `AccountActivated`. |
| **9. Signup & User Registration** | `POST /api/v1/auth/signup/register` & `POST /api/v1/auth/user/register` | `[AllowAnonymous]`, rate-limited | Enforces `ISecurityPolicyService` / `ITenantPasswordValidator` + breached denylist; signup tokens signed with dedicated `SignupSecurity:HmacKey`; `SelfServiceSignupController.SendOtp` returns clean `ErrorResponse` on failure (no 500). |

*(Log Hygiene: `ResendEmailSender`, `DevEmailSender`, and `DevSmsSender` redact plaintext OTPs and fragment reset tokens from logs; `ScripeEmailTemplateService` & `MessageTemplateSeeder` share dynamic `ExpiresInMinutes` across EN/AR templates.)*

---

## 7. Implemented Frontend, Mobile, CLI & Docs Portal Architecture

### 7.1 `SCRIPE-Frontend` (`4a81c5a7f`)
- **Consolidated Recovery & Session Cleanup:** Removed `/forgot-password` and `/reset-password` from `RouteGuard` `STANDARD_AUTH_PAGES`. Consolidated recovery onto unified `PasswordRecoveryView` & `useRecoveryInitialLink` (React 19 StrictMode-safe `isMountedRef`, `#token=` parsing + `window.history.replaceState` URL scrubbing, `?_tenant=`/`?redirect=`/`?email=` continuity, `/logout` + store/cache/cookie/broadcast purge prior to `/login?reset=success`, `<bdi dir="ltr">` email isolation, mobile responsive `OtpInputField` with clipped `input-otp`).
- **Policy-Driven UI Primitives:** Built `@core/ui/password-policy-field` (`PasswordWithPolicyField`) + `PasswordPolicyChecklist` backed by `src/core/common/password-policy.ts` across all 6 password surfaces (`PasswordRecoveryView`, `ForceChangePasswordView`, `AccountSecurityView`, `SetupStep1Security`, Signup, and `AdminRoleDialogs` with zero `"P@ssw0rd"` literal & `"Reset password for <Name>"`). `ProfileService.changePassword` resolves `(me?.adminId ?? me?.id ?? "").trim()` fail-closed; `profile.{en,ar}.ts` uses policy-agnostic helper copy.
- **MFA Wall & Client Security Hygiene:** Added `MFA_ENROLL_ALLOWED_ROUTES` (`RouteGuard`), mandatory amber `<Alert variant="warning">` in `AccountSecurityView`, removed `sessionStorage["dev_access_token"]`, dropped `access_token` from `AuthService.buildOidcConsentForm`, bound 401 refresh/logout across every `api-factory.ts` module client, added `NEXT_PUBLIC_IDENTITY_API_URL` to `redirect-safety.ts`, set `; Secure` over HTTPS on `scr_auth_state`, and removed `ignoreBuildErrors` + added CSP/`X-Frame-Options: DENY`/`Referrer-Policy`/`Permissions-Policy`/`X-Content-Type-Options` in `next.config.ts`.

### 7.2 `SCRIPE-Coach-App` (`a51a129`)
- Migrated `Requires2FA` state from plaintext `(username, password)` to single-use `twoFactorPendingToken` redeemed via `POST /api/v1/auth/user/2fa/verify` (`41d9016`).
- Implemented `PasswordPolicyBloc`, `PasswordRecoveryBloc`, `ChangePasswordBloc`, `MfaSetupBloc`, `MustChangePassword`/`mfa_enroll` routing, and accurate `auth_api.dart` documentation (`ee21319`, `6dbb4d2`).
- Hardened `OfflineLease` (`24h` max offline horizon + monotonic `last_seen_utc` watermark with `5m` clock-rollback tolerance), `DatabaseManager` post-purge `AppDatabase` re-open, shared-device cross-account DB isolation, and fail-closed `OutboxRepository` quarantine (`03a25ef`, `a51a129` — **`429/429` Flutter tests passed**).

### 7.3 `SCRIPE-Dev-Tools` (`e838fe5`) & `SCRIPE-Docs-Portal` (`b546511`)
- **`SCRIPE-Dev-Tools/scripe-cli`:** Removed `"auth"` from `UTILITY_CATEGORIES` in `arch-check-scanner.ts`; added `BE-037` (critical on auth/session/passkey/recovery, warning on 8 legacy RBAC handlers), `BE-038`, and `BE-039`; registered `Verification.VerifierKey` in `SECRET_REGISTRY` (`security.ts`); achieved byte-for-byte parity on `scripe-cli/docs/rules/security-and-infrastructure.md` (`12,439` chars).
- **`SCRIPE-Docs-Portal` & Interactive `/archify` Hub:** Closed `DRIFT-01..09` across EN + 7 languages and published 5 Story-enabled Archify v3.3.0 artifacts in `SCRIPE-Docs-Portal/public/archify-hub/` registered in `src/data/archify-catalog.ts` (`0` errors / `0` warnings via `check-render-output.mjs`):
  - **Super Full-Stack:** `/archify-hub/identity-auth-recovery-hardening-fullstack.html`
  - **Backend Pillar:** `/archify-hub/backend-auth-session-pipeline.html`, `/archify-hub/auth-recovery-lifecycle.html`, `/archify-hub/identity-auth-security-erd.html`
  - **Frontend Pillar:** `/archify-hub/frontend-auth-recovery-mvvm.html`

---

## 8. Final Sign-Off Ledger

| Verification / Governance Gate | Owner(s) | Final Status | Verified Evidence Basis |
|---|---|---|---|
| **59-Finding Register & Architecture Reference** | `@pm-gate` | **Complete & Signed Off (`GO`)** | All 59 rows `Verified Closed`; 14/6 schema verified; 0 ephemeral naming hits |
| **OWASP ASVS 5.0.0 Matrix, Threat Model & Independent Security Review** | `@sec-architect` | **`APPROVED FOR TRACK 1 CLOSURE`** | Deliverables C, D, H verified (`366549467`, `4a81c5a7f`, `a51a129`, `e838fe5`, `b546511`, synced `.agents/skills/`) |
| **Backend Policy, Recovery, Schema & Session Implementation + Review** | `@be-policy`, `@be-session`, `@be-reviewer` | **Complete & Approved** | `90/90` build (`0` err); `arch-check` `94` (`0` crit); `645/645` `API.UnitTests`, `200/200` `AuthorizationGates`, `1,288` `Identity.Application.Tests` |
| **Multi-DB Migrations, `SCRIPE_UAT` Seeding & Unmocked Playwright E2E** | `@qa-team` | **Complete & Passed (`5/5`)** | `PG`/`SQL`/`Oracle` migrations (`62/62` Applied); `2x` seeding `0` drift; `5/5` E2E (`1.1m`) + `12/12` PNGs |
| **Frontend Implementation, UI/UX, RTL, Mobile & Reviewer Sign-Off** | `@fe-auth`, `@fe-reviewer`, `@ui-ux-expert` | **Complete & Approved** | `tsc` `0`; `lint` `0`; `19,734` locale keys `0` missing; `arch-check` `92` (`0` crit); `79/79` (`422/422`) Vitest; `12/12` PNG inspection |
| **Mobile App (`SCRIPE-Coach-App`) Security & Offline Hardening** | `@mobile-coach` | **Complete & Passed** | `a51a129`; `flutter test` `429/429` (`00:27`) |
| **CLI Gates & Docs Portal + Archify `/archify` Parity** | `@devtools-docs`, `@platform-docs`, `@coordinator` | **Complete & Verified** | `e838fe5` (`9/9` CLI auth tests); `b546511` (`scripe validate-locales --docs` `0`; `5/5` Archify HTMLs `0` errors); synced root `.agents/skills/` |
