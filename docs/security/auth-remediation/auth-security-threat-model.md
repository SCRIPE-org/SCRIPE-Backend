# SCRIPE Identity & Authentication Security Threat Model

> **Frontend migration.** For the Vite client and Node host, follow the [current runtime and identity boundary](../frontend-runtime.md). The deployment topology, framework-specific instructions and results below describe the earlier federation baseline. Revalidate them against the migration candidate.

**Document ID:** Deliverable D (`auth-security-threat-model.md`)  
**Branch:** `security/identity-auth-complete-hardening`  
**Audit Baseline Date:** 2026-11-23  
**Author Role:** Security & OWASP Architecture Lead (`sec-architect`)  
**Methodology:** STRIDE per DFD Element + DREAD Scoring (1–10 scale; any threat with DREAD >= 7 requires a named mitigation and owner prior to shipping)  
**Target Standards:** OWASP ASVS 5.0.0 (V3, V6–V11, V13, V16), NIST SP 800-63B-4, SCRIPE 5-Layer Defense Architecture

---

## 1. Scope, High-Value Assets & Trust Boundaries

### 1.1 High-Value Protected Assets
1. **Signing & Verification Secrets:** `Jwt:Secret`, `Verification:VerifierKey`, `SignupSecurity:HmacKey`, `Csrf:Secret`, `IdEncryption:Key`, `Security:SudoSigningKey`, OpenIddict signing/encryption PFX certificates, SAML IdP signing PFX certificate.
2. **Primary Credentials & Hashes:** `Admin.PasswordHash`, `User.PasswordHash`, `PasswordHistory` records, `Admin.TwoFactorSecret`, `User.TwoFactorSecret`, backup codes, WebAuthn COSE `PublicKey` credentials.
3. **Session & Step-Up Credentials:** Access JWTs (`admin`, `tenantId`, `hierarchy_path`, `imp`, `mcp`, `mfa_enroll`, `jti`, `scripe_iat_ms`), `RefreshToken` (`scr_refresh_token` httpOnly cookie), `OidcSession` (`scr.oidc.session`), `Sudo` tickets (`X-Sudo-Token` / `scripe_sudo_token`), `TwoFactorPendingToken`, `PasswordResetToken` (`magic-link` / `reset-grant`), `OtpCode`, `PersonalAccessToken` (`scr_pat_...`), `ApiKey` (`X-API-Key`).
4. **Tenant & Principal Isolation Boundaries:** `Platform Admin` (`TenantId == null`, `IsSuperAdmin`, `IsProtected`), multi-level `Tenant` hierarchies (`ParentTenantId`), `AdminRoles`/`PermissionScopes`/`RestrictedFields`, `AdminDelegation`, and `SCRIPE-Coach-App` encrypted SQLite youth-sports DB (`coach.db` + `db_key`).

### 1.2 Trust Boundary Architecture Diagram

```mermaid
flowchart LR
  subgraph Untrusted["Zone 0: Untrusted Clients & External Channels"]
    Browser["Web Browser (Next.js 16 SPA)"]
    Mobile["SCRIPE-Coach-App (Flutter Mobile)"]
    IdP["External IdPs (Google, MS, Apple, FB, OIDC, SAML)"]
    Inbox["Email / SMS OOB Channels"]
  end

  subgraph Edge["Zone 1: Edge, Proxy & Browser Security"]
    NextProxy["Next.js proxy.ts & RouteGuard"]
    CorsCsrf["CORS + FetchMetadata + CsrfMiddleware + RateLimiter"]
    CookieMW["CookieAuthMiddleware (/api/v1/auth/* & change-password)"]
  end

  subgraph AuthCore["Zone 2: Identity Pipeline & Authorization Gates"]
    JwtPat["JwtBearer + PAT Auth + AccountRevocationCache + Live DB Status"]
    CidrGate["TrustedCidrEnforcementMiddleware"]
    Walls["MustChangePasswordMiddleware (mcp) + RequireMfaEnrollmentMiddleware (mfa_enroll)"]
    SudoGate["SovereignAccountSecurityBehavior (ISovereignSudoProtectedCommand)"]
    OidcSaml["OpenIddict Server & SamlServerService"]
  end

  subgraph IdentityData["Zone 3: Policy, Mutation & Persistence"]
    PolicySvc["ISecurityPolicyService + TenantPasswordValidator"]
    PwdMut["IPasswordMutationService + PasswordHasher ($s2$)"]
    SessionSvc["ISessionIssuerService + SudoService + OtpService"]
    DbRedis["IdentityDbContext (PG/SQL/Oracle + .IgnoreQueryFilters()) & Redis"]
  end

  Browser -->|"HTTPS + Bearer/Cookie + X-CSRF-Token"| CorsCsrf
  Mobile -->|"HTTPS Bearer + FlutterSecureStorage"| CorsCsrf
  IdP -->|"JWT / SAML Assertion + state/nonce/PKCE"| OidcSaml
  Inbox -->|"6-digit OTP or #token fragment"| Browser
  Browser --> NextProxy
  CorsCsrf --> CookieMW --> JwtPat --> CidrGate --> Walls --> SudoGate
  SudoGate --> PolicySvc --> PwdMut --> DbRedis
  SudoGate --> SessionSvc --> DbRedis
  OidcSaml -->|"GetOidcIdentity"| SessionSvc
```

### 1.3 STRIDE-per-DFD Element Baseline

| DFD Element | S | T | R | I | D | E | SCRIPE Auth Control Focus |
|---|---|---|---|---|---|---|---|
| **External Entity** (Browser, Coach App, External IdP, OOB User) | X | | X | | | | Credentials, OIDC/SAML signatures, WebAuthn UV, `AuditService` non-repudiation |
| **Process** (Auth Handlers, Middlewares, `SudoService`, `JwtService`, `RouteGuard`, `AuthBloc`) | X | X | X | X | X | X | `ISecurityPolicyService`, `IPasswordMutationService`, `ISessionIssuerService`, rate limiting, anti-enumeration, privilege ceilings |
| **Data Store** (`IdentityDbContext`, `OtpCode`, `PasswordResetToken`, `PasswordHistory`, Redis Cache, `TokenVault`, `coach.db`) | | X | X | X | X | | Salted/pre-hashed passwords, HMAC/SHA-256 token digests, encrypted IDs, Redis fail-closed revocation, SQLite3MultipleCiphers + `PurgeService` |
| **Data Flow** (HTTPS API calls, Cookies, `#token` fragments, Consent POSTs, Offline Sync) | | X | | X | X | | TLS 1.3, `__Host-XSRF-TOKEN`, `SameSite`, fragment `#token=`, redaction of OTPs/tokens in logs & URLs |

---

## 2. Boundary-by-Boundary Threat Analysis & DREAD Matrix

### 2.1 Boundary A — Principal Boundaries (Admin vs User vs Platform Admin) & Pre-Auth Lookups

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-A01** | **E** / **T** | **Pre-Auth Cross-Tenant Lookup Poisoning / Case Collisions:** `AdminRepository.DiscoveryQueries.cs:77-121`, `UserRepository.cs:48-57`, `OtpCodeRepository.cs:29-140` match emails without `.Trim().ToLowerInvariant()` and without filtering `IsActive && IsAccountActivated && !IsDeleted && Tenant.IsActive && !Tenant.IsSuspended`. Mixed-case emails fail on PG/Oracle; deactivated accounts can be picked first for reset (`HIGH-09`). | 7 | 9 | 7 | 7 | **7.5** | Normalize all emails `.Trim().ToLowerInvariant()`, enforce active/activated/tenant predicates on discovery & reset queries, never reactivate disabled accounts (`@be-policy`). |
| **TH-A02** | **I** / **E** | **Encrypted ID Downgrade / Raw `TenantId` Exposure:** `ValidateSetupTokenQueryHandler.cs:106` exposes raw `Guid? TenantId` and PII on expired/used tokens (`MED-11`); `AdminResetPasswordWithOtp` silently ignores malformed `TenantIds[]` (`HIGH-01`). | 6 | 8 | 7 | 6 | **6.8** | Return encrypted `TenantId` (`string?`), blank PII when `!isValid`, and fail closed (`422`) on undecryptable encrypted IDs (`@be-policy`). |
| **TH-A03** | **E** | **`User` Auth Policy & `MustChangePassword` Asymmetry:** `User` entity lacks `PasswordLastChanged`, `change-password`, `force-change-password`, login `LogLoginAttemptAsync`, and `MustChangePassword` JWT/middleware enforcement (`MED-01`), allowing imported/compromised users to bypass forced password rotation. | 8 | 9 | 8 | 8 | **8.3** | Add `User.PasswordLastChanged`, enforce `User.MustChangePassword` (`mcp=true` + middleware), add `user/change-password` & `user/force-change-password`, log all `User` auth attempts (`@be-policy`, `@be-session`). |
| **TH-A04** | **E** | **Password Policy & BCrypt 72-Byte Bypass:** `ChangeAdminPassword`, `RegisterUser`, `RegisterTenantSelfService` bypass `ITenantPasswordValidator` (`CRIT-01`, `CRIT-02`); `PasswordHasher.cs` truncates UTF-8 >72 bytes (`6.2.8`/`6.2.9`); `ResetAdminPassword`/`ManualSetup` resolve policy from `AdminRoles` ignoring `admin.TenantId` (`HIGH-08`); no breached denylist or history (`HIGH-10`). | 9 | 10 | 9 | 9 | **9.3** | Enforce `IPasswordMutationService` + `ISecurityPolicyService` everywhere, pre-hash (`$s2$`) UTF-8 -> SHA-256 -> Base64 -> BCrypt while keeping `$2*$` compatibility, embed >=3,000 breached denylist + `PasswordHistory` (`@be-policy`, `@be-session`). |

---

### 2.2 Boundary B — Multi-Tenant Password Recovery (`OTP` + `Magic-Link` + `ResetGrantToken` + `TenantIds[]`)

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-B01** | **I** | **Admin Email Enumeration Oracle (`429` vs `202`):** `AdminRequestPasswordResetCommandHandler.cs:87-102` + `AdminAuthController.ExternalAndReset.cs:143-156` return `429 Too Many Requests` after >3 tries ONLY for existing admin emails, while unknown emails return `202 Accepted` (`CRIT-03`). | 7 | 10 | 10 | 8 | **8.8** | Return uniform `202 Accepted { sent: true, message: null, retryAfterSeconds: null }` on cooldown/non-existent accounts; unify `"password-reset"` limiter across Admin & User (`@be-policy`). |
| **TH-B02** | **T** / **E** | **Broken Multi-Workspace `Magic-Link` & `TenantIds[]` Mismatch:** Magic-link request picks 1 arbitrary admin (`GetByEmailForPasswordResetAsync`), inserts a phantom `OtpCode` (silently revoking active OTPs), Step 2 returns all workspaces, and Step 3 silently ignores `TenantIds[]` (`HIGH-01`). | 8 | 9 | 8 | 7 | **8.0** | Replace `looksLikeToken` guessing with `PasswordResetToken` (`Purpose="magic-link"|"reset-grant"`), preserve `ScopedTenantId` / `AllowedTenantIdsJson`, validate `selectedTenantIds` subset in Step 3 (`@be-policy`). |
| **TH-B03** | **S** / **I** | **Magic-Link Credential Leakage & Unlimited Brute-Force:** Reset link uses missing `App:FrontendUrl` (always `admin.scripe.org`), transports raw `?token=` in query string (Referer/proxy/history exposure, `LOW-01`), and has **0 per-token failure cap** (`HIGH-01`). | 8 | 8 | 7 | 7 | **7.5** | Use `ITenantUrlResolver`, transport token in `#token=...&email=...` URL fragment (`window.history.replaceState` strip on mount), cap `PasswordResetToken.FailedAttempts` at 5 via `ExecuteUpdateAsync` (`@be-policy`, `@fe-auth`). |
| **TH-B04** | **D** / **R** | **Premature OTP Burn + Concurrent Replay + Zero Forensic Audit:** Both OTP reset handlers consume OTP *before* `ITenantPasswordValidator` (`HIGH-02`), burning valid OTPs on HTTP `422`, and emit zero `IAuditService` logs. | 7 | 9 | 8 | 8 | **8.0** | Validate password policy + history BEFORE consuming credential; then consume `ResetGrantToken`/`OtpCode`/`PasswordResetToken` atomically inside transaction (`ExecuteUpdateAsync` `rowsAffected == 1`); log `AuditEventTypes.PasswordReset` (`@be-policy`). |
| **TH-B05** | **E** | **Post-Reset MFA/CIDR Bypass & `RouteGuard` Stale-Session Conflict:** Auto-login after email reset would bypass 2FA + CIDR. Conversely, `RouteGuard` currently bounces logged-in users off `/forgot-password` & `/reset-password`, and leaving workspace cookies alive lets `/login` silently auto-login into the old session (`HIGH-12`). | 9 | 9 | 8 | 7 | **8.3** | Keep **NO auto-login** (require full login + MFA/CIDR). Remove `/forgot-password` & `/reset-password` from `STANDARD_AUTH_PAGES` bounce, call `logout()` + `clearSessionOnLoginMount()` + `queryClient.clear()` + `authBroadcast.broadcastLogout()` before redirecting to `/login?reset=success` (`@fe-auth`). |

---

### 2.3 Boundary C — Admin Impersonation Privilege Ceilings & Takeover Paths

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-C01** | **E** | **Impersonation `PermissionScopes` Escalation:** `ImpersonateAdminCommandHandler.PrivilegeCeiling.cs:22-87` checks `IsSuperAdmin`, `Permissions`, and `RestrictedFields`—**but omits `PermissionScopes`**. An admin restricted to `own` / `own_tenant` scope can impersonate a peer holding `hierarchy` / `all_tenants` scope (`HIGH-05`). | 9 | 9 | 8 | 7 | **8.3** | Enforce strict scope dominance per permission (`all_tenants/all/global=4 > hierarchy=3 > own_tenant=2 > own=1`) inside `CheckTargetPrivilegeCeiling` (`@be-session`). |
| **TH-C02** | **E** | **`ForceChangePassword` Target-Account Takeover During Impersonation:** `ForceChangePasswordCommandHandler` does not reject `_currentUser.IsImpersonating` and preserves `ImpersonatorAdminId` on rotated tokens—letting an impersonator overwrite a `mcp=true` target's password with zero current password, zero 2FA, zero Sudo, and zero `admins.reset_password` permission (`HIGH-05`). | 10 | 9 | 8 | 7 | **8.5** | Reject `_currentUser.IsImpersonating` at entry of `ForceChangePassword`, `ChangeAdminPassword`, and ALL password/2FA/passkey/Sudo handlers (`@be-session`). |
| **TH-C03** | **E** | **Missing Target Eligibility & Sudo Gate on `ImpersonateAdmin`:** `ImpersonateAdminCommand` lacks `ISovereignSudoProtectedCommand`, and `ImpersonateAdminCommandHandler` omits `!admin.IsAccountActivated`, `admin.LockoutEnd`, and `admin.Tenant.IsActive`/`IsSuspended` (`HIGH-05`). | 8 | 8 | 7 | 7 | **7.5** | Implement `ISovereignSudoProtectedCommand` on `ImpersonateAdminCommand`; enforce full target + tenant active/activated/non-locked checks (`@be-session`). |
| **TH-C04** | **E** | **Impersonation Escape to OIDC/SAML RP/SP:** `GetOidcIdentityQueryHandler.cs:68-158` exchanges an impersonated `scr_refresh_token` (`ImpersonatorAdminId != null`) into an `OidcSession` without rejecting impersonation (`MED-02`), letting an impersonator mint standalone downstream SSO sessions beyond the 8h impersonation ceiling. | 8 | 8 | 7 | 6 | **7.3** | Reject `refreshToken.ImpersonatorAdminId != null` in `GetOidcIdentityQueryHandler` (`@be-session`). |

---

### 2.4 Boundary D — OIDC / OAuth2 & SAML 2.0 Bridges

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-D01** | **E** | **OIDC/SAML `MustChangePassword` & `mfa_enroll` Bypass:** `GetOidcIdentityQueryHandler.cs:68-158` lets an admin/user with `MustChangePassword == true` (blocked on API routes by `MustChangePasswordMiddleware`) exchange `scr_refresh_token` via `/oidc/login` for OIDC/SAML tokens (`MED-02`). | 8 | 9 | 8 | 7 | **8.0** | Reject `MustChangePassword == true` and `IsTwoFactorEnrollmentRequired` inside `GetOidcIdentityQueryHandler` (`@be-session`). |
| **TH-D02** | **S** / **E** | **Cross-IdP Spoofing & Unverified Email Linking:** Risk if social/OIDC/SAML callbacks link accounts by unverified email or permit subject-swap across providers. | 9 | 7 | 6 | 7 | **7.3** | Baseline Verified: `ExternalAuthService`, `OidcClientService`, `SamlClientService` enforce JWKS/X.509 signatures, `(IdentityProviderId, ProviderKey)` subject-first lookup (`sso.subjectMismatch`), `EmailVerified == true` (`email_verified`/`xms_edov`), and single-use `IExternalAuthStateStore` tickets (`ASVS 6.8.1–6.8.3`). Maintain & re-verify in Stage 5. |
| **TH-D03** | **I** / **T** | **Consent `access_token` Exposure & `redirect-safety.ts` Microservice Drift:** `AuthService.ts:124` submits unused `access_token` in consent HTML form (`MED-17`), while `redirect-safety.ts:51-60` ignores `NEXT_PUBLIC_IDENTITY_API_URL` (`MED-16`). | 6 | 8 | 7 | 6 | **6.8** | Remove unused `access_token` field from `buildOidcConsentForm`; add `NEXT_PUBLIC_IDENTITY_API_URL` to `redirect-safety.ts` while keeping strict origin allowlist (`@fe-auth`). |

---

### 2.5 Boundary E — Sudo Step-Up, Mandatory 2FA Wall (`mfa_enroll=true`) & FIDO2 Passkeys (AAL2+)

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-E01** | **S** / **E** | **Sudo TOTP Replay, Lockout Race & 1-Level Parent Drift:** `SudoService.Verification.cs:129-135` omits `CheckAndTrackTotpReplay` (60s replay) and backup codes; `SudoService.PolicyAndLockout.cs:46-55` races `GetStringAsync`+`SetStringAsync` past 5 attempts; `GetTenantRequires2FaAsync` stops at 1 parent level (`MED-03`). | 8 | 8 | 7 | 7 | **7.5** | Add `CheckAndTrackTotpReplay` + backup-code verification, atomic failure increment, recursive `ISecurityPolicyService.MfaPolicy.Require2FA`, and block `_currentUser.IsImpersonating` (`@be-session`). |
| **TH-E02** | **D** / **E** | **`MustChangePassword` (`mcp=true`) + `Require2FA` (`mfa_enroll=true`) Deadlock / Bypass:** Enabling `Require2FA` at login without ordering against `MustChangePassword` either deadlocks onboarding/reset admins (`mcp=true && !IsTwoFactorEnabled`) or lets `ForceChangePassword` bypass mandatory 2FA enrollment. Additionally, Passkey registration requires Sudo (`ISovereignSudoProtectedCommand`), which would deadlock if `RequireMfaEnrollmentMiddleware` blocks `/auth/sudo/*`! | 9 | 8 | 8 | 8 | **8.3** | Enforce deterministic stage order: `Credentials -> 2FA Challenge -> mcp=true -> mfa_enroll=true`. Whitelist `2fa/enable`, `2fa/confirm`, `passkeys/registration/*`, `/auth/sudo/*`, policy GETs, `principal`, `refresh`, `logout`, `revoke` in `RequireMfaEnrollmentMiddleware`; return refreshed tokens on enrollment completion (`@be-session`). |
| **TH-E03** | **E** / **D** | **Passkey AAL2+ TOTP Stacking & `StaySignedIn` Mismatch:** `Fido2PasskeyService.Assertion.cs:159-168` verifies `UP && UV` (AAL2+), yet `VerifyPasskeyAuthenticationCommandHandler.TokenIssuance.cs:62-75` stacks TOTP on top and drops `StaySignedIn` vs `CookieAuthMiddleware` (`HIGH-11`). | 6 | 9 | 8 | 7 | **7.5** | Route through `ISessionIssuerService` with `HybridMfaPolicy.RequiresSecondFactor(admin, false, mfaSatisfied: true)`, propagate `StaySignedIn`, enforce `mcp` / `mfa_enroll` (`@be-session`). |
| **TH-E04** | **E** | **Same-Millisecond `ForceChangePassword` Self-Revocation & `ChangeAdminPassword` Weak 2FA:** `ForceChangePassword` offsets `RefreshToken` by `+2ms` but `JwtService` stamps `UtcNow`, causing `AccountRevocationCache` (`>=`) to reject the new JWT (`HIGH-06`). `ChangeAdminPassword` uses weak TOTP check (`HIGH-07`) and logs caller out. | 8 | 7 | 7 | 8 | **7.5** | Return exact `DateTimeOffset` cutoff from `MarkRevokedAsync`, stamp replacement tokens at `revokedAt + 5ms`, rotate `ChangeAdminPassword` in-place via `CookieAuthMiddleware` + atomic transaction (`@be-session`). |

---

### 2.6 Boundary F — Cookies, CSRF, CORS, Redirects, Microservice Transport & Prod Config

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-F01** | **I** / **T** | **Prod Host/CORS Over-Permission & Missing FE Security Headers:** `appsettings.Production.json:11,41` permits `localhost;127.0.0.1` in `AllowedHosts` and preview Vercel URL in `Cors:AllowedOrigins`; `next.config.ts` ignores TS build errors and sets no CSP / `X-Frame-Options` / `Referrer-Policy` / `X-Content-Type-Options` (`HIGH-15`). | 8 | 9 | 7 | 8 | **8.0** | Strip `localhost;127.0.0.1` and preview URL from Prod config; remove `ignoreBuildErrors: true`; configure Next.js security `headers()` (`@be-session`, `@fe-auth`). |
| **TH-F02** | **I** | **Frontend `dev_access_token` in `sessionStorage` & Unstripped URL Tokens:** `SecureTokenService` persists live JWT to `sessionStorage["dev_access_token"]` in dev (`HIGH-14`); `ResetPasswordView`, `SetupAccountView`, `MagicLinkCallbackView` leave `?otp=`/`?token=`/`?email=` in browser history (`HIGH-14`). | 7 | 9 | 8 | 6 | **7.5** | Remove `dev_access_token` `sessionStorage` write; strip `?otp=`/`?token=`/`#token=`/`?email=` immediately via `window.history.replaceState` (`@fe-auth`). |
| **TH-F03** | **E** / **D** | **Cookie Eviction Bypass on `AccountController` & Microservice 401 Refresh Gap:** `POST /api/v1/account/sessions/revoke-all` sits outside `/api/v1/auth/*` so `CookieAuthMiddleware` never deletes `scr_refresh_token`/`scr.oidc.session`/`scripe_sudo_token` (`MED-06`). `auth/di.ts` wires 401 refresh only on `getBaseApiService()`, breaking microservice clients (`MED-16`). `proxy.ts` trusts client-set `scr_auth_state` (`MED-18`). | 7 | 9 | 7 | 7 | **7.5** | Clear cookies via shared `AuthCookiePolicy` on `AccountController` (and extend `CookieAuthMiddleware` for `/admins/*/change-password`); bind 401 refresh/logout handlers on every `api-factory.ts` client; harden `scr_auth_state` / document SSR boundary (`@be-session`, `@fe-auth`). |

---

### 2.7 Boundary G — `SCRIPE-Coach-App` Mobile Auth, SQLite Encryption & Offline Lease Threat Model

| Threat ID | STRIDE | Threat Scenario & Observed Baseline Vulnerability | D | R | E | A | DREAD Avg | Target Mitigation & Owner |
|---|---|---|---|---|---|---|---|---|
| **TH-G01** | **I** | **Plaintext Password Held in `Requires2FA` State:** `SCRIPE-Coach-App/lib/core/auth/auth_state.dart:62-75` & `auth_bloc.dart:148-151,177-194` keep plaintext `username` & `password` in BLoC memory because `UserLoginCommandHandler` omits `TwoFactorPendingToken` (`HIGH-14`). | 8 | 9 | 7 | 7 | **7.8** | Issue single-use `TwoFactorPendingToken` from `UserLoginCommandHandler` and migrate Coach App `Requires2FA` state to store `twoFactorPendingToken` only — zero plaintext password retention (`@be-session`, `@mobile-coach`). |
| **TH-G02** | **E** / **T** | **7-Day Unsigned `OfflineLease` & Local Wall-Clock Manipulation:** `OfflineLease.dart:68-140` stores an **unsigned** `max_offline_until` timestamp (`now + 7 days`) and compares against `DateTime.now()`. After a remote password reset / compromise / account deactivation, an offline device remains `Authenticated` for up to 7 days, and local clock rollback bypasses expiration (`MED-20`). | 8 | 8 | 7 | 7 | **7.5** | Bound offline lease TTL via server policy (`SessionPolicy` / signed server lease cutoff when online), track monotonic high-water timestamp (`last_seen_utc`) in `FlutterSecureStorage` so backward clock tampering triggers `LeaseStatus.expired`, and document online-revocation vs offline-lease containment window (`@mobile-coach`, `@be-session`). |
| **TH-G03** | **D** / **I** | **Post-Purge `AppDatabase` Re-Open Failure & Missing Mobile Password Recovery:** After `PurgeService.purge()` crypto-shreds `db_key` + deletes `coach.db`, `AppDatabase` singleton lacks a clean re-open path on same-process re-login (`design.md:340`, `MED-20`). Coach App also has zero Forgot/Reset/Change Password or `MustChangePassword` handling (`MED-20`). | 7 | 8 | 7 | 7 | **7.3** | Implement `AppDatabase` re-open factory post-purge, wire `MustChangePassword` (`mcp=true`), `change-password`, and `forgot/reset-password` flows in `SCRIPE-Coach-App` with dynamic `PasswordPolicyDto` (`@mobile-coach`). |

---

## 3. Target Unified Authentication & Step-Up Pipeline State Machine

```text
[1. Primary Authentication] (Password | Passkey UP+UV | OIDC/SAML | Magic-Link | Phone OTP | QR)
       │
       ├──(Account/Tenant inactive, unactivated, soft-deleted, or locked per ISecurityPolicyService)──► [REJECT 401/403]
       │
       ▼
[2. MFA Challenge Gate] (HybridMfaPolicy)
       ├─ Enrolled MFA && NOT (Passkey UV || TrustIdpMfa || IdP amr/acr):
       │     └─► Issue single-use TwoFactorPendingToken (empty JWT/refresh; NO plaintext password retained)
       │          ──► POST /auth/{admin|user}/2fa/verify (TOTP + replay check OR backup code)
       ▼
[3. MustChangePassword Gate] (Admin or User: MustChangePassword == true || IsPasswordExpiredAsync == true)
       ├─ True  ──► Issue restricted JWT ("mcp": "true")
       │             └─► MustChangePasswordMiddleware blocks all API & GetOidcIdentity routes except
       │                 force-change-password / change-password / password-policy / principal / refresh / logout
       ▼
[4. Mandatory 2FA Enrollment Gate] (effectivePolicy.MfaPolicy.Require2FA && !IsTwoFactorEnabled && !hasActivePasskey)
       ├─ True  ──► Issue restricted JWT ("mfa_enroll": "true")
       │             └─► RequireMfaEnrollmentMiddleware blocks all API & GetOidcIdentity routes except
       │                 2fa/enable, 2fa/confirm, passkeys/registration/*, /auth/sudo/*, principal, refresh, logout
       ▼
[5. Full Authenticated Session] (ISessionIssuerService)
       └─► Enforce SessionPolicy (AccessTTL, RefreshTTL, AbsoluteMaxLifetime, MaxConcurrentSessions)
       └─► Per-request: JwtBearer + AccountRevocationCache (scripe_iat_ms > cutoff) + Live DB Status + TrustedCidr
```

---

## 4. Residual Risks & Explicit Assumptions

1. **Email / SMS OOB Channel Compromise (ASVS 6.3.6 / 6.6.1):** Email OTP / magic-link reset proves single-factor inbox possession. By enforcing **NO auto-login** after out-of-band reset, compromised email alone cannot bypass enrolled TOTP/Passkey MFA or CIDR allowlists; however, accounts without MFA enrolled rely on inbox integrity (mitigated by `Require2FA` enforcement).
2. **Offline Device Window (`SCRIPE-Coach-App`):** A genuinely offline mobile device cannot receive real-time `SESSION_REVOKED` notifications until connectivity resumes. Server-bounded lease horizons + monotonic clock high-water checks + immediate `PurgeService.purge()` crypto-shred on lease expiry or `401 SESSION_REVOKED` bound the exposure window.
3. **Configurable Tenant Composition Rules (ASVS 6.2.5):** While ASVS 5.0.0 V6.2.5 discourages mandatory character-class rules, enterprise B2B tenants may enable `PasswordRequireUppercase/Lowercase/Number/Special`. SCRIPE mitigates user frustration by permitting arbitrary spaces/Unicode, >=128-char passphrases without 72-byte BCrypt truncation, and >=3,000 breached-password checking.
