# Backend Passkeys, MFA, Sudo, and Sessions Security Audit (`SCRIPE-Backend`)

**Repository:** `SCRIPE-Backend` (branch `feat/central-identity-federation`)  
**Scope:** Read-only code and test-suite verification across WebAuthn/FIDO2 Passkeys, TOTP/2FA & Backup Codes, Sudo Step-Up Enforcement, Sessions & Section 6 Cross-Flow Parity, and Entitlement vs. Security Policy Reconciliation.  
**Status:** Stage 2 Read-Only Audit Complete (no application source or test files modified).

---

## Executive Summary

| Severity | Count | Key Findings |
|---|---|---|
| **High** | 8 | `SESS-01` (`CookieAuthMiddleware` wipes `scr_refresh_token` on `/sessions/revoke-all` even on 403 Sudo challenge), `SESS-02` (`Require2FA` vs `Identity.2FA.Enabled=false` permanent lockout), `SESS-03` (Non-SuperAdmin Platform Admin blocked from `Enable2FACommand`), `MFA-01` (60s TOTP replay window vs ±2-step/150s validity), `MFA-02` (plaintext TOTP secrets & unsalted 40-bit SHA-256 backup codes), `MFA-03` (`Confirm2FACommandHandler` missing lock/replay/lockout/rate-limit), `PK-01` (soft-deleted `AdminPasskey` blocked from re-registration by unfiltered unique index), `SUDO-01` (`ValidateCurrentSessionElevationAsync` ignores post-issuance factor upgrades) |
| **Medium** | 7 | `MFA-04` (partitioned TOTP/backup lock keys `2fa:verify-lock` vs `sudo:verify-lock`), `MFA-05` (`ConfirmUser2FACommandHandler` missing feature/impersonation/already-enabled/audit/policy-lockout checks), `MFA-06` (federated passwordless accounts blocked on password-gated `Disable2FA`/`ChangePassword`), `PK-02` (`VerifyPasskeyAuthentication` omits `admin.IsDeleted` and mutates `SignatureCounter`/`LastUsedAt` before tenant health checks), `PK-03` (`BiometricSudoVerify` mutates passkey/challenge before impersonation failure and misreports `SessionContextMissing`), `SUDO-02` (Sudo coverage gaps on Support PIN, `RevokeSession`, `ChangeAdminPassword`, `UpdateAccountDossier`, `TransferProtection`, IdP/OAuth app mutations), `SESS-04` (`RevokeSessionCommandHandler` triggers account-wide cutoff; token-reuse handler skips audit & SignalR revocation) |
| **Low** | 5 | `PK-04` (registration UV=`preferred` vs assertion UV=`required`, unused `ChallengeTtlSeconds`, default `https://localhost:3000` fallback), `PK-05` (`AdminPasskey.DeviceName` `[MaxLength(100)]` drift, unlocalized Passkey/Sudo error strings, admin-only passkey coverage), `SUDO-03` (dead `[RequireSudoVerification]` attribute & `Identity.Application` namespace filter), `SUDO-04` (`BiometricSudoVerify` uses `_currentUser.TenantId` instead of `admin.TenantId` for lockout thresholds), `SESS-05` (`Disable2FACommandHandler` omits explicit `_sudoService.LockAsync`) |

### Quick Summary of Severity Breakdown

- **High (8):** `PK-01`, `MFA-01`, `MFA-02`, `MFA-03`, `SUDO-01`, `SESS-01`, `SESS-02`, `SESS-03`
- **Medium (7):** `PK-02`, `PK-03`, `MFA-04`, `MFA-05`, `MFA-06`, `SUDO-02`, `SESS-04`
- **Low (5):** `PK-04`, `PK-05`, `SUDO-03`, `SUDO-04`, `SESS-05`

---

## 1. Passkeys (`WebAuthn` / `FIDO2`)

### 1.1 Verified Clean Controls

1. **Real `Fido2NetLib` (`4.3.2`) Cryptographic Verification:** `Directory.Packages.props:42-43` pins `Fido2` and `Fido2.Models` `4.3.2`. Registration (`Fido2PasskeyService.Registration.cs:217-231`) and assertion (`Fido2PasskeyService.Assertion.cs:195-211`) invoke `MakeNewCredentialAsync` and `MakeAssertionAsync` with full `OriginalOptions` validation rather than manual stubbing.
2. **UP & UV Enforcement + AAL2+ MFA Satisfaction:** Authentication ceremonies enforce `UserVerificationRequirement.Required` (`Fido2PasskeyService.Assertion.cs:56,107`) and explicitly reject missing authenticator `UserPresent` (`0x01`) or `UserVerified` (`0x04`) flags (`Fido2PasskeyService.Assertion.cs:159-168`). `VerifyPasskeyAuthenticationCommandHandler.Verification.cs:147-172,200` checks `(authenticatorBytes[32] & 0x05) == 0x05` before setting `mfaSatisfied = true` for `HybridMfaPolicy`.
3. **Synced Passkeys (`signCount == 0`) & Clone Detection:** `Fido2NetLib` `4.3.2` accepts `0 -> 0` for synced/cloud passkeys while throwing on backward (`5 -> 4`) and stagnant non-zero (`5 -> 5`) counters. This is backed by real cryptographic ES256 tests in `tests/Identity.Application.Tests/Fido2PasskeyServiceTests.cs:326-423`.
4. **Atomic Single-Use Challenge Consumption:** `PasskeyChallengeStore.cs:99-190` and `WebAuthnChallengeRepository.cs:153-190` bind challenges to `CeremonyType` (`registration`, `authentication`, `sudo`), optional `AdminId`, normalized `Origin`, `ExpiresAt > now`, `!IsUsed`, and mandatory `ChallengeToken`, and evict distributed/in-memory challenge cache entries upon consumption.
5. **Origin & Multi-Subdomain RP ID (`admin.scripe.org`) Validation:** `Fido2PasskeyService.OriginPolicy.cs:69-194`, `Fido2PasskeyService.cs:65-125,163-216`, and `appsettings.example.json:498-513` enforce strict HTTPS-only origins in non-dev environments, single-label wildcard matching (`https://*.admin.scripe.org`), and parent RP ID resolution (`AllowedRpIds: ["localhost", "admin.scripe.org"]`). Note that custom tenant portals outside `admin.scripe.org` cannot share `admin.scripe.org` credentials without the `AdminPasskey.RpId` migration tracked separately in `IDENTITY_AS_BUILT_AUDIT.md` (`GAP-05`).
6. **Multi-Workspace Discoverable Privacy:** `BeginPasskeyAuthenticationCommandHandler.cs:202-209` drops `AllowCredentials` (`null`) when an identifier matches multiple active tenant admins without a `TenantId`, avoiding cross-workspace credential enumeration.
7. **Admin-Side Last-Credential Protection & Rate Limiting:** `SudoService.cs:211-243` blocks `RemovePasskey` with `422 Identity.LastCredentialLocked` when removing the sole passkey of an admin without TOTP under `Require2FA` or passwordless accounts. Public/Sudo passkey endpoints in `PasskeyController.cs:111,133,173,193` enforce `[EnableRateLimiting("passkey-auth")]` (default 12 requests per `OidcAndPasskeyRateLimitingTests.cs:62-66`).

### 1.2 Verified Passkey Findings

#### `PK-01` [High] — Soft-Deleted `AdminPasskey` Blocked from Re-Registration by Unfiltered Global Unique Index on `CredentialId`
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Persistence/Configurations/AdminPasskeyConfiguration.cs:29-30`
  - `src/Modules/Identity/Identity.Infrastructure/Migrations/SqlServer/20261022190405_Initial.cs:3300-3305`
  - `src/Modules/Identity/Identity.Infrastructure/Persistence/IdentityDbContext.Indexes.cs:215-233`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/RemovePasskeyCommandHandler.cs:87-88`
  - `src/Core/Core.Infrastructure/Database/BaseDbContext.cs:780-783`
  - `src/Modules/Identity/Identity.Infrastructure/Persistence/Repositories/AdminPasskeyRepository.cs:60-85`
- **Observed Defect:** `AdminPasskeyConfiguration.cs:30` creates an unfiltered unique index on `CredentialId` (`builder.HasIndex(p => p.CredentialId).IsUnique()`), and `ApplyProviderSpecificIndexFilters` (`IdentityDbContext.Indexes.cs:215-233`) only filters `RolePermission`—never `AdminPasskey`. Meanwhile, `RemovePasskeyCommandHandler.cs:87` calls `_passkeyRepository.Delete(passkey)`, which `BaseDbContext.cs:780-783` converts into a soft delete (`IsDeleted = true`). Because `AdminPasskeyRepository.CredentialExistsAsync` (`AdminPasskeyRepository.cs:74-75`) filters `!p.IsDeleted`, re-registering an authenticator that deterministically reuses/re-issues a previously soft-deleted `CredentialId` passes handler uniqueness validation (`CompletePasskeyRegistrationCommandHandler.cs:127-138`) and throws a database unique-constraint violation (`DbUpdateException`), surfaced at line `226-234` as a generic `"The attestation response was invalid"` validation error.
- **Reproduction:** Register a non-discoverable or deterministic-ID hardware passkey (`CredentialId = X`), delete it via `DELETE /api/v1/auth/passkeys/{id}` (soft-deleted, row stays in `AdminPasskeys`), then complete registration again with the same `CredentialId = X`.
- **Impact:** Permanent inability to re-enroll the same physical credential after removal across SQL Server, PostgreSQL, and Oracle.
- **Smallest Fix:** Add a provider-specific filtered unique index (`"IsDeleted" = 0` on SQL Server / Oracle equivalent or composite / physical-delete policy) on `AdminPasskeys.CredentialId` (matching `RolePermission` in `IdentityDbContext.Indexes.cs:215-233`), or hard-delete revoked `AdminPasskey` records in `RemovePasskeyCommandHandler`.
- **Required Test:** Persistence test deleting an `AdminPasskey` (`IsDeleted = true`) and re-inserting an active `AdminPasskey` with the same `CredentialId`, while still rejecting duplicate active `CredentialId` values.

#### `PK-02` [Medium] — `VerifyPasskeyAuthenticationHandler` Omits `admin.IsDeleted` Guard & Mutates `SignatureCounter`/`LastUsedAt` Before Checking Tenant Health
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Persistence/Repositories/AdminRepository.cs:155-161`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/VerifyPasskeyAuthenticationCommandHandler.Verification.cs:45-121,203-206`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/VerifyPasskeyAuthenticationCommandHandler.TokenIssuance.cs:45-60`
- **Observed Defect:**
  1. `GetByIdTrackedIgnoreFiltersAsync` (`AdminRepository.cs:159-160`) queries `.AsQueryableIgnoreFilters().FirstOrDefaultAsync(a => a.Id == id, ct)` without `!a.IsDeleted`. `VerifyPasskeyAuthenticationCommandHandler.Verification.cs:68-121` checks `admin.IsActive`, `admin.IsAccountActivated`, and `admin.LockoutEnd`, but **never checks `admin.IsDeleted`**. (Contrast `BeginPasskeyAuthenticationCommandHandler.cs:112,149,168`, which checks `!a.IsDeleted`.) Any soft-deleted admin whose `IsActive` remains `true` (e.g., race, direct soft-delete, data repair) passes verification.
  2. Tenant health checks (`IsActive`, `IsDeleted`, `IsSuspended`) only execute in `VerifyPasskeyAuthenticationCommandHandler.TokenIssuance.cs:45-60` **after** `.Verification.cs:203-206` has already persisted `passkey.SignatureCounter = newSignCount`, `passkey.IsBackedUp`, and `passkey.LastUsedAt = DateTime.UtcNow` via `_unitOfWork.SaveChangesAsync(ct)`.
- **Impact:** Soft-deleted `IsActive == true` admins can authenticate via passkey; suspended/deactivated-tenant admins get passkey state mutated on rejected logins.
- **Smallest Fix:** Add `if (admin.IsDeleted)` (alongside tenant active/deleted/suspended validation or loaded via `GetWithRolesAsync` / tenant repo) inside `VerifyAssertionAndAccountHealthAsync` **before** signature verification and counter persistence.
- **Required Test:** Unit tests verifying `admin.IsDeleted = true && admin.IsActive = true` fails `VerifyPasskeyAuthentication` with `401 InvalidCredentials`, and suspended/deleted tenant login does not call `SaveChangesAsync` to update `SignatureCounter` or `LastUsedAt`.

#### `PK-03` [Medium] — `BiometricSudoVerifyCommandHandler` Mutates Passkey & Consumes Challenge Before Rejecting Impersonation (and Misreports Error Code) + Lacks `IsAdmin` Guard
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/BiometricSudoVerifyCommandHandler.cs:71-73,80-197,200-215`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.TicketIssuance.cs:24-29`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.Verification.cs:60-66`
- **Observed Defect:** Unlike `VerifySudoCommandHandler` (`SudoService.Verification.cs:60-66`), `BiometricSudoVerifyCommandHandler.cs:71-78` checks neither `_currentUser.IsAdmin` nor `_currentUser.IsImpersonating` at entry. When an impersonating operator calls `POST /api/v1/auth/passkeys/sudo-verify`, the handler atomically consumes the `WebAuthnChallenge`, verifies the assertion, advances `passkey.SignatureCounter` and `LastUsedAt`, commits `SaveChangesAsync(ct)`, and resets Sudo failure counters (`lines 80-197`). Only on line `202` does `_sudoService.IssueElevationTicketAsync` throw `InvalidOperationException` for impersonation (`SudoService.TicketIssuance.cs:24-29`), which `BiometricSudoVerifyCommandHandler.cs:204-214` catches indiscriminately and converts to `401 "Identity.SessionContextMissing"`.
- **Impact:** Misleading HTTP `401 SessionContextMissing` error instead of `403 ImpersonationWriteForbidden`, plus needless DB state mutations during a forbidden impersonation call. Also omits `_currentUser.IsAdmin` verification (relying only on `[AdminOnly]` at controller level).
- **Smallest Fix:** Guard `!_currentUser.IsAdmin` (`403`) and `_currentUser.IsImpersonating` (`Error.Forbidden(ErrorCodes.ImpersonationWriteForbidden, ...)`) at the top of `BiometricSudoVerifyCommandHandler.Handle` before lockout check and challenge consumption.
- **Required Test:** Unit test asserting `BiometricSudoVerifyCommandHandler` with `IsImpersonating = true` returns `403 ImpersonationWriteForbidden` without consuming `WebAuthnChallenge` or updating `AdminPasskey`.

#### `PK-04` [Low] — Registration `UserVerification` (`preferred`) vs Mandatory Assertion `UserVerification` (`required`), Unused `ChallengeTtlSeconds`, and Silent `localhost` Origin Fallback
- **Locations:**
  - `src/Host/API/appsettings.example.json:516`
  - `src/Modules/Identity/Identity.Infrastructure/Services/WebAuthnOptions.cs:51,61`
  - `src/Modules/Identity/Identity.Infrastructure/Services/Fido2PasskeyService.Registration.cs:75`
  - `src/Modules/Identity/Identity.Infrastructure/Services/Fido2PasskeyService.Assertion.cs:56,160-168`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/PasskeyChallengeStore.cs:17`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.Passkey.cs:88`
  - `src/Modules/Identity/Identity.Infrastructure/Services/Fido2PasskeyService.OriginPolicy.cs:63-64`
- **Observed Defect:**
  1. `WebAuthnOptions.UserVerification` defaults to `"preferred"` (`appsettings.example.json:516`), which `Fido2PasskeyService.Registration.cs:75` passes into `RequestNewCredential` without enforcing `UserVerified` on attestation. However, assertions unconditionally set `UserVerificationRequirement.Required` and throw on `!parsedAuthData.UserVerified` (`Assertion.cs:56,165-168`). A hardware key registered without PIN/UV succeeds enrollment and fails every future passkey login and Sudo prompt.
  2. `WebAuthnOptions.ChallengeTtlSeconds` (`WebAuthnOptions.cs:51`) is never referenced anywhere in `Identity`; both `PasskeyChallengeStore.cs:17` and `SudoService.Passkey.cs:88` hardcode `TimeSpan.FromMinutes(5)`.
  3. `Fido2PasskeyService.OriginPolicy.cs:63-64` silently falls back to `"https://localhost:3000"` if all configured `Origin` / `AllowedOrigins` / `Origins` entries are empty or invalid instead of failing closed.
- **Smallest Fix:** Default `UserVerification` to `"required"` (or enforce `UserVerified` on registration if AAL2+ is mandatory), inject `IOptions<WebAuthnOptions>` into challenge TTL calculation, and fail closed if no valid origin pattern is configured in non-Development environments.

#### `PK-05` [Low] — `AdminPasskey.DeviceName` DataAnnotation Length Drift, Hardcoded English Errors, and Admin-Only Scope
- **Locations:**
  - `src/Modules/Identity/Identity.Domain/Entities/AdminPasskey.cs:53` vs `AdminPasskeyConfiguration.cs:19`, `20261115215915_AddPasskeyAndWebAuthnSecurityFields.cs:67-75`, `CompletePasskeyRegistrationCommandValidator.cs:20`, `RenamePasskeyCommandValidator.cs:17`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/BeginPasskeyRegistrationCommandHandler.cs:74,81,97,109`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/CompletePasskeyRegistrationCommandHandler.cs:77,83,104,136,232`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/BiometricSudoVerifyCommandHandler.cs:73,95,110,118,143,213`
  - `src/Modules/Identity/Identity.Application/Resources/en.json:1-70`
  - `src/Host/API/Controllers/Auth/PasskeyController.cs:53,74,172,192,230,246,266`
- **Observed Defect:**
  1. `AdminPasskey.DeviceName` still carries `[MaxLength(100)]` (`AdminPasskey.cs:53`) while EF configuration, SQL/PG/Oracle migrations, and FluentValidation allow `200` chars (`101–200`-char names break any DataAnnotations validation).
  2. Passkey handlers and `BiometricSudoVerifyCommandHandler` emit hardcoded English strings rather than `ILocalizer` keys, and `Identity.Application/Resources/en.json` lacks passkey/sudo translations (`Select-String` returned 0 keys for `passkey|sudo|webauthn`).
  3. Passkey support is strictly Admin-only (`[AdminOnly]` on `PasskeyController`; zero `UserPasskey` entity or user passkey endpoints exist in `src/`).

---

## 2. TOTP / 2FA & Backup Codes

### 2.1 Verified Clean Controls

1. **Pending Enrollment Secret Isolation:** `Enable2FACommandHandler` (`Admin.Authentication.cs:15-25`, `Enable2FACommandHandler.cs:98`) and `EnableUser2FACommandHandler.cs:115-118` store `TwoFactorSecret` and hashed backup codes while keeping `IsTwoFactorEnabled = false` until confirmation. Both `Admin.VerifyTotpCode` / `VerifyAndConsumeBackupCode` (`Admin.Authentication.cs:55,71`) and `User.VerifyTotpCode` / `VerifyAndConsumeBackupCode` (`User.cs:192,203`) guard on `IsTwoFactorEnabled == true`, so unconfirmed pending secrets can never bypass login, Sudo, or `RequireMfaEnrollmentMiddleware`.
2. **Pending 2FA Ticket Hardening:** `TwoFactorPendingTicketService` generates 32-byte cryptographically random opaque tokens stored under SHA-256 cache keys with 5-minute TTL, strict Admin-vs-User binding, 5-attempt cap, and atomic single-use `ConsumeAsync`, tested in `ExternalAuthTicketAndMfaPolicyTests.cs:88-265` and `VerifyUser2FACommandHandlerTests.cs:128-195`.
3. **2FA Disablement Policy Checks:** `Disable2FACommandHandler.cs:144-192` and `DisableUser2FACommandHandler.cs:140-195` validate password, TOTP/backup code, lockout thresholds, and refuse disabling TOTP when `Require2FA` is active (with passkey fallback exemption for Admins only).

### 2.2 Verified TOTP & Backup Code Findings

#### `MFA-01` [High] — TOTP Replay Guard Window (60s) Is Shorter Than Verification Window (±2 Steps = Up to 150s)
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Services/TfaService.cs:58`
  - `src/Modules/Identity/Identity.Domain/Entities/Admin.Authentication.cs:94-109`
  - `src/Modules/Identity/Identity.Domain/Entities/User.cs:221-236`
- **Observed Defect:** `TfaService.VerifyCode` (`TfaService.cs:58`) calls `totp.VerifyTotp(code, out _, new VerificationWindow(2, 2))`, accepting codes from 5 consecutive 30-second steps (`[t-2, t-1, t, t+1, t+2]`), giving a valid 6-digit code up to **150 seconds** of validity. However, `Admin.CheckAndTrackTotpReplay` (`Admin.Authentication.cs:99-103`) and `User.CheckAndTrackTotpReplay` (`User.cs:226-230`) only block replay when `timeSinceLastUse.TotalSeconds < 60 && LastTwoFactorCodeUsed == hashedCode`.
- **Reproduction:**
  1. Wait until clock reaches step `t` where `code` is generated for `t` (or submit `code` generated at step `t+2` / `t+1`).
  2. Authenticate with `code` on `POST /api/v1/auth/admin/2fa/verify` (accepted under `VerificationWindow(2, 2)`).
  3. Wait **61 seconds** (`timeSinceLastUse.TotalSeconds >= 60`).
  4. Replay the exact same `code` on `POST /api/v1/auth/sudo/verify` or `2fa/disable` while it still lies within `[t-2, t+2]`.
- **Impact:** A captured or shoulder-surfed 6-digit TOTP code can be replayed across login, Sudo, password change, or 2FA disablement after 60 seconds. (Even simpler: `Otp.NET`'s `VerifyTotp(..., out long timeStepMatched, ...)` should verify `timeStepMatched > lastUsedTimeStep`, or if timestamp-based tracking is retained, the block duration must cover the full `>= 150` seconds and never overwrite earlier `LastTwoFactorCodeUsedAt` for an already-used step.)
- **Smallest Fix:** Persist `LastTotpTimeStepUsed` (from `totp.VerifyTotp(code, out var matchedStep, ...)`) and reject `matchedStep <= LastTotpTimeStepUsed`, or as an immediate non-schema stopgap, widen the code-reuse rejection window in `Admin.Authentication.cs:100` and `User.cs:227` from `< 60` to `< 180` seconds (`VerificationWindow(1, 1)` = 90s + safety margin).
- **Required Test:** Time-stepped TOTP unit test using `OtpNet.Totp` verifying replay rejection at `+65s` and `+90s` within the accepted `VerificationWindow`.

#### `MFA-02` [High] — TOTP Shared Secrets Stored in Plaintext & Backup Codes Use Unsalted SHA-256 Over 40-Bit Strings
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Services/TfaService.cs:19-64,78-108`
  - `src/Modules/Identity/Identity.Domain/Entities/Admin.Authentication.cs:22,55-60`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/EnableUser2FACommandHandler.cs:116`
- **Observed Defect:**
  1. `TfaService.GenerateSetupInfo` returns raw Base32 secrets, which `Admin.EnableTwoFactor` (`Admin.Authentication.cs:22`) and `EnableUser2FACommandHandler.cs:116` store directly in `Admins.TwoFactorSecret` / `Users.TwoFactorSecret`. `TfaService.VerifyCode` (`TfaService.cs:55`) passes `TwoFactorSecret` directly to `Base32Encoding.ToBytes(secret)` with no encryption at rest (`IDataProtectionProvider` or `ISovereignCryptoService`).
  2. `TfaService.GenerateBackupCodes` (`TfaService.cs:98-108`) builds 8-character codes from a 32-character alphabet (`~40 bits` entropy: `32^8 = 2^40`) and hashes them via unsalted `SHA256.HashData(Encoding.UTF8.GetBytes(code))` (`TfaService.cs:94-95`) with no input normalization (whitespace/hyphens/case).
- **Impact:** Database read exposure (backups, SQL injection, insider access) yields immediate perpetual TOTP cloning for every MFA-enrolled admin and user, plus trivial offline GPU/rainbow cracking of 40-bit unsalted backup codes.
- **Smallest Fix:** Encrypt `TwoFactorSecret` using ASP.NET Core `IDataProtectionProvider` or `ISovereignCryptoService` (with legacy plaintext read fallback during migration/rewrap) and increase backup code length/entropy (e.g., 10–12 chars or 64+ bits) hashed with HMAC-SHA256 or per-record/per-account key-ed salt after normalizing case/hyphens.

#### `MFA-03` [High] — Admin `Confirm2FACommandHandler` Missing Distributed Lock, TOTP Replay Tracking, Lockout Counting, & Endpoint Rate Limiting; `RegenerateBackupCodes` Also Unthrottled/Unlocked
- **Locations:**
  - `src/Host/API/Controllers/Auth/AdminAuthController.TwoFactorAndSecurity.cs:24-29,44-50,96-102,120-127`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Confirm2FACommandHandler.cs:97-107`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/RegenerateBackupCodesCommandHandler.cs:61-80`
- **Observed Defect:**
  1. `AdminAuthController.TwoFactorAndSecurity.cs` puts `[EnableRateLimiting("Login")]` ONLY on `Verify2FA` (`line 73`), leaving `Enable2FA` (`line 24`), `Confirm2FA` (`line 44`), `Disable2FA` (`line 96`), and `RegenerateBackupCodes` (`line 120`) without `[EnableRateLimiting]` (contrast `UserAuthController.TwoFactorAndExternal.cs:51,78,102`, which puts `[EnableRateLimiting("Login")]` on `Confirm2FA`, `Verify2FA`, and `Disable2FA`).
  2. `Confirm2FACommandHandler.cs:97-105` calls `_tfaService.VerifyCode(admin.TwoFactorSecret, request.Code)` directly with **no `TwoFactorAttemptLockHelper`**, **no `LockoutEnd` check**, **no `AccountLockoutRecordingHelper.RecordAdminFailureAsync`**, and **no `CheckAndTrackTotpReplay`** (`admin.ConfirmTwoFactor()` executes without recording `LastTwoFactorCodeUsed`, allowing the setup confirmation code to be immediately replayed on `VerifySudo`, `Disable2FA`, or `Verify2FA`).
  3. `RegenerateBackupCodesCommandHandler.cs:61-79` lacks `TwoFactorAttemptLockHelper`, lacks `IsActive`/`IsDeleted`/`LockoutEnd`/tenant checks, never calls `AccountLockoutRecordingHelper.RecordAdminFailureAsync` on wrong codes, and returns `ErrorCodes.TwoFactorInvalidCode` even when `CheckAndTrackTotpReplay` rejects a replay (`line 78`).
- **Impact:** Unlimited 6-digit TOTP brute-force on `2fa/confirm` and `2fa/backup-codes/regenerate` without account lockout or `[EnableRateLimiting]`, plus replay of the enrollment TOTP code during its validity window.
- **Smallest Fix:** Apply `[EnableRateLimiting("Login")]` (or `"passkey-auth"`) to `Confirm2FA`, `Disable2FA`, and `RegenerateBackupCodes` on `AdminAuthController`; wire `TwoFactorAttemptLockHelper`, account/lockout checks, `AccountLockoutRecordingHelper.RecordAdminFailureAsync`, and `CheckAndTrackTotpReplay` into `Confirm2FACommandHandler` and `RegenerateBackupCodesCommandHandler`.

#### `MFA-04` [Medium] — Cross-Endpoint TOTP & Backup Code Lock Partitioning (`2fa:verify-lock:admin` vs `sudo:verify-lock` vs Unlocked Handlers)
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/TwoFactorAttemptLockHelper.cs:23` (`"2fa:verify-lock:{scope}:{principalId:N}"`)
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.Verification.cs:158` (`"sudo:verify-lock:{adminId:N}"`)
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Verify2FACommandHandler.cs:104`, `Disable2FACommandHandler.cs:107`, `ChangeAdminPasswordCommandHandler.cs:128`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Confirm2FACommandHandler.cs`, `RegenerateBackupCodesCommandHandler.cs`
- **Observed Defect:** `Verify2FACommandHandler`, `Disable2FACommandHandler`, and `ChangeAdminPasswordCommandHandler` serialize on `"2fa:verify-lock:admin:{id:N}"`, `SudoService.Verification.cs:158` serializes on a completely different key `"sudo:verify-lock:{adminId:N}"` (plus an independent `FailureLockByAdmin` `SemaphoreSlim`), and `RegenerateBackupCodesCommandHandler` / `Confirm2FACommandHandler` take no lock at all.
- **Impact:** Concurrent HTTP requests submitting the same single-use backup code or TOTP simultaneously to `POST /api/v1/auth/sudo/verify` and `POST /api/v1/auth/admin/2fa/disable` (or `/backup-codes/regenerate`) do not mutually exclude each other, enabling TOCTOU backup-code double consumption or cross-endpoint TOTP replay when both load the initial unmutated `Admin` state.
- **Smallest Fix:** Standardize all admin TOTP/backup-code consumers (`Verify2FA`, `Confirm2FA`, `Disable2FA`, `RegenerateBackupCodes`, `ChangeAdminPassword`, and `SudoService`) on the single shared lock key `"2fa:verify-lock:admin:{id:N}"` via `TwoFactorAttemptLockHelper.AcquireAsync`.

#### `MFA-05` [Medium] — `ConfirmUser2FACommandHandler` Bypasses `Identity.2FA.Enabled` Gate, Impersonation Check, Already-Enabled Check, Tenant Lockout Policy, & Security Audit Logging
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/ConfirmUser2FACommandHandler.cs:46-99`
  - Compare: `EnableUser2FACommandHandler.cs:59-70,99-104`, `Confirm2FACommandHandler.cs:61-90,109-120`
- **Observed Defect:**
  1. Does not check `if (user.IsTwoFactorEnabled)` (silently returns `true` for already-enabled users).
  2. Does not check `IFeatureChecker` (`Identity.2FA.Enabled`) or `_currentUser.IsImpersonating` / `_currentUser.TenantId` cross-tenant boundary.
  3. Uses static `_securityOptions.MaxFailedAttempts` (`lines 79-82`) instead of `AccountLockoutRecordingHelper.RecordUserFailureAsync` with `ISecurityPolicyService` tenant overrides.
  4. Emits no `AuditEventTypes.TwoFactorEnabled` security audit log and does not acquire `TwoFactorAttemptLockHelper`.
- **Smallest Fix:** Align `ConfirmUser2FACommandHandler` with `Confirm2FACommandHandler` and `VerifyUser2FACommandHandler` (add `IsTwoFactorEnabled`, `Identity.2FA.Enabled`, impersonation/tenant checks, `TwoFactorAttemptLockHelper`, `AccountLockoutRecordingHelper.RecordUserFailureAsync`, and `IAuditService` logging).

#### `MFA-06` [Medium] — Password-Gated `Disable2FA` / `ChangePassword` Behavior on Passwordless SSO Accounts & Passkey-Only Admins
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Disable2FACommandHandler.cs:127`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/DisableUser2FACommandHandler.cs:120`
  - `src/Modules/Identity/Identity.Application/Commands/Admin/ChangeAdminPasswordCommandHandler.cs:146,160-170`
  - `src/Modules/Identity/Identity.Application/Commands/User/ChangeUserPasswordCommandHandler.cs:111,124-154`
- **Observed Defect:**
  1. All four handlers unconditionally call `_passwordHasher.Verify(request.Password, principal.PasswordHash)` and reject on mismatch, leaving passwordless SSO-provisioned admins/users (`PasswordHash` null/empty) unable to disable TOTP or bootstrap a local password through these flows.
  2. Both `ChangeAdminPasswordCommand` and `ChangeUserPasswordCommand` ignore Passkeys (not checking passkey assertion or `ISovereignSudoProtectedCommand`), relying purely on `CurrentPassword` + optional `TwoFactorCode` (TOTP/backup code).

---

## 3. Sudo / Step-Up Mode & Sensitive Mutation Coverage

### 3.1 Verified Clean Controls

1. **Cryptographic Session-Bound Ticket Engine:** `SudoService.cs:110-112`, `SudoService.TicketIssuance.cs:15-53`, and `SudoService.Validation.cs:21-155` issue HMAC-SHA256 signed `v1.<payload>.<sig>` tickets with a 15-minute TTL (`ElevationTtl = 900s`), cached in `IDistributedCache` (`sudo:ticket:{jti}` and `sudo:session:{adminId}:{sessionHash}`), strictly bound to `AdminId` and SHA-256 of the caller's active `sid`/`jti` claim.
2. **Cookie & Header Precedence Anti-Bypass:** `SudoService.Validation.cs:126-155` enforces fail-closed precedence (`explicitToken` > `X-Sudo-Token` header > `scripe_sudo_token` HttpOnly `SameSite=Lax; Path=/api` cookie from `SudoCookieExtensions.cs`): presenting an invalid/forged `X-Sudo-Token` header never falls back to a valid cookie.
3. **Anti-Downgrade Factor Policy on Issuance & Lockout:** `SudoService.PolicyAndLockout.cs:139-183` and `SudoService.Verification.cs:103-134` block password fallback whenever `Require2FA` or TOTP/Passkey enrollment exists (`Identity.SudoPolicyDowngradeRefused`, `403 Forbidden`), require Passkeys over TOTP for SuperAdmins/protected admins or passkey-only admins, enforce tenant-policy lockout after N failures (`sudo:fail:`/`sudo:lockout:`), and immediately clear tickets on `LockSudo` (`SudoService.cs:183-208`).

### 3.2 Verified Sudo Findings

#### `SUDO-01` [High] — `ValidateCurrentSessionElevationAsync` Does Not Re-Validate Ticket `MethodUsed` After Factor Enrollment Upgrade
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.Validation.cs:89-123`
  - `src/Modules/Identity/Identity.Application/Behaviors/SovereignAccountSecurityBehavior.cs:71-89`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.PolicyAndLockout.cs:139-183`
- **Observed Defect:** When `SudoService.IssueBoundTicketInternalAsync` issues a ticket, it stores `MethodUsed` (`"password"`, `"totp"`, or `"passkey"`) in `SudoTicketCacheRecord` (`SudoService.TicketIssuance.cs:40-48`). However, `ValidateCurrentSessionElevationAsync` (`SudoService.Validation.cs:89-123`) only verifies signature, expiry, `AdminId`, `SessionHash`, and `TokenSha256` against cache — it **never checks whether `cachedRecord.MethodUsed` still satisfies `EvaluateFactorPolicyAsync(admin, ct)`**.
- **Reproduction:**
  1. An admin with no MFA enrolled calls `POST /api/v1/auth/sudo/verify` with `Method = "password"`, receiving a 15-minute `scripe_sudo_token` (`MethodUsed = "password"`).
  2. Within that window, the admin enrolls their first Passkey (`CompletePasskeyRegistration`) or enables TOTP (`Confirm2FA`), upgrading `MandatoryFactorPolicy` to `PasskeyRequired` / `TwoFactorRequired` (`PolicyAndLockout.cs:149-174`).
  3. With the same `"password"` Sudo cookie/header, the admin calls `DELETE /api/v1/auth/passkeys/{id}`, `POST /api/v1/admins/{id}/impersonate`, or `PUT /api/v1/account/security` (`UpdateAccountSecurityCommand`).
  4. `ValidateCurrentSessionElevationAsync` returns `IsValid = true`, permitting the high-risk action using a `"password"`-verified Sudo ticket even though `"password"` is now prohibited by policy.
- **Impact:** Violates the non-downgrading Sudo policy invariant across the remaining ticket TTL (up to 15 minutes) whenever a stronger factor is added or tenant `Require2FA` is enabled mid-session.
- **Smallest Fix:** Inside `ValidateCurrentSessionElevationAsync` (or immediately after enrolling a strong factor / confirming 2FA), re-evaluate `EvaluateFactorPolicyAsync` and fail closed with `Identity.SudoPolicyDowngradeRefused` if `!policyEval.AvailableMethods.Contains(cachedRecord.MethodUsed, StringComparer.Ordinal)` (or invalidate active Sudo session tickets on factor upgrade).
- **Required Test:** Unit test in `SudoEngineSecurityTests` verifying that a `"password"` Sudo ticket becomes invalid for `ValidateCurrentSessionElevationAsync` immediately after a Passkey or TOTP factor is added to the admin.

#### `SUDO-02` [Medium] — Sensitive Account, Session & Identity Federation Mutations Missing Server-Side `ISovereignSudoProtectedCommand`
- **Locations:**
  - Protected (verified): 18 commands implementing `ISovereignSudoProtectedCommand` with `EnforceStrictStepUp => true` (`CreateAccountGovernanceActionCommand`, `CreateAccountIntegrationItemCommand`, `DeactivateAccountCommand`, `DeleteAccountIntegrationItemCommand`, `RevokeAccountDelegationCommand`, `RollPersonalAccessTokenCommand`, `UpdateAccountSecurityCommand`, `UpdatePersonalAccessTokenCommand`, `ImpersonateAdminCommand`, `Disable2FACommand`, `InitiateAdminExternalLoginLinkCommand`, `RegenerateBackupCodesCommand`, `RevokeAllSessionsCommand`, `UnlinkAdminExternalAccountCommand`, `BeginPasskeyRegistrationCommand`, `CompletePasskeyRegistrationCommand`, `RemovePasskeyCommand`, `RenamePasskeyCommand`).
  - Unprotected sensitive mutations observed:
    - `CreateAccountPlanActionCommand` (`Commands/Account/CreateAccountPlanActionCommand.cs:14-24`, handler `:67-87`): rotates 6-digit `SupportVerificationPin` without Sudo.
    - `RevokeSessionCommand` (`RevokeSessionCommandHandler.cs`): revokes an active session without Sudo (`RevokeAllSessionsCommand` enforces Sudo).
    - `ChangeAdminPasswordCommand` (`ChangeAdminPasswordCommandHandler.cs:146-170`) & `UpdateAccountDossierCommand` (`UpdateAccountDossierCommand.cs:12-37`): password rotation and email/username changes do not implement `ISovereignSudoProtectedCommand` (`UpdateAccountDossierCommand` relies on `VerificationOtpCode`).
    - `TransferProtectionCommand` (`TransferProtectionCommand.cs:12-22`): transfers the tenant `IsProtected` guardian flag without Sudo.
    - `CreateIdentityProviderCommand`, `UpdateIdentityProviderCommand`, `DeleteIdentityProviderCommand`, `CreateOAuthApplicationCommand`, `UpdateOAuthApplicationCommand`, `DeleteOAuthApplicationCommand`, `RegenerateOAuthSecretCommand`: tenant/platform SSO trust roots & OAuth client secrets do not implement `ISovereignSudoProtectedCommand`.
- **Impact:** Session hijacking or stolen Bearer JWT permits rotating support verification PINs, transferring tenant protection, revoking arbitrary individual sessions, or modifying SSO/OAuth IdP trust roots without step-up verification.
- **Smallest Fix:** Implement `ISovereignSudoProtectedCommand` (`EnforceStrictStepUp => true`) on `CreateAccountPlanActionCommand` (when `ActionType == "RotateSupportPin"`), `TransferProtectionCommand`, `RevokeSessionCommand`, `ChangeAdminPasswordCommand` (with Sudo replacing or complementing TOTP), and tenant/platform IdP & OAuth secret/config mutations after confirming frontend Sudo modal wiring.

#### `SUDO-03` [Low] — Dead `[RequireSudoVerification]` Attribute & Namespace-Coupled Behavior
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Behaviors/SovereignAccountSecurityAttributes.cs:7`
  - `src/Modules/Identity/Identity.Application/Behaviors/SovereignAccountSecurityBehavior.cs:48-50,71`
- **Observed Defect:** `RequireSudoVerificationAttribute` is never inspected by `SovereignAccountSecurityBehavior` or anywhere else in `src/`. Additionally, `SovereignAccountSecurityBehavior.cs:48-50` returns immediately for any request whose namespace does not contain `"Identity.Application"`, so any future cross-module command implementing `ISovereignSudoProtectedCommand` would silently skip IP allowlist and Sudo enforcement.
- **Smallest Fix:** Remove the unused `[RequireSudoVerification]` attribute (or enforce it in `SovereignAccountSecurityBehavior`) and guard non-`Identity.Application` commands explicitly if `ISovereignSudoProtectedCommand` is moved to `Core.Application`.

#### `SUDO-04` [Low] — `BiometricSudoVerify` Resolves Lockout Policy Against `_currentUser.TenantId` Instead of `admin.TenantId`
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.PolicyAndLockout.cs:40-44`
  - `src/Modules/Identity/Identity.Application/Commands/Passkey/BiometricSudoVerifyCommandHandler.cs:125,184`
  - Compare: `src/Modules/Identity/Identity.Infrastructure/Services/SudoService.Verification.cs:217-219`
- **Observed Defect:** `RecordFailedAttemptAsync(adminId, method)` passes `_currentUser.TenantId` (which carries the `X-Tenant-Context` drill-down tenant ID for Platform Admins) into `RecordFailedAttemptInternalAsync`, whereas `VerifyAndIssueAsync` passes `admin.TenantId`. A drilled-down Platform Admin failing biometric Sudo gets locked out under the target tenant's lockout settings instead of platform policy.
- **Smallest Fix:** Look up `admin.TenantId` (or use `null` for platform admins) consistently across both `VerifySudo` and `BiometricSudoVerify`.

### 3.3 Sensitive Mutation Sudo Coverage Matrix

| Mutation / Endpoint | Command | `ISovereignSudoProtectedCommand` (`EnforceStrictStepUp`) | Additional Guard / Finding |
|---|---|---|---|
| `POST /auth/passkeys/registration/begin` | `BeginPasskeyRegistrationCommand` | Yes (`true`) | Handler also redundantly calls `ValidateCurrentSessionElevationAsync` (`BeginPasskeyRegistrationCommandHandler.cs:85-100`). |
| `POST /auth/passkeys/registration/complete` | `CompletePasskeyRegistrationCommand` | Yes (`true`) | Also blocks impersonation (`CompletePasskeyRegistrationCommandHandler.cs:79-85`). |
| `DELETE /auth/passkeys/{id}` | `RemovePasskeyCommand` | Yes (`true`) | Enforces `CanRemovePasskeyAsync` (`LastCredentialLocked`). |
| `PATCH /auth/passkeys/{id}/name` | `RenamePasskeyCommand` | Yes (`true`) | Owner check + impersonation block. |
| `POST /auth/admin/2fa/enable` | `Enable2FACommand` | No | Pre-activation secret generation; blocked by `SESS-03` for non-SuperAdmin Platform Admins. |
| `POST /auth/admin/2fa/confirm` | `Confirm2FACommand` | No | Requires valid TOTP; **missing** lock/lockout/replay/rate-limit (`MFA-03`). |
| `POST /auth/admin/2fa/disable` | `Disable2FACommand` | Yes (`true`) | Requires Password + TOTP/backup code; checks `Require2FA` (`Disable2FACommandHandler.cs:127-192`). |
| `POST /auth/admin/2fa/backup-codes/regenerate` | `RegenerateBackupCodesCommand` | Yes (`true`) | Requires TOTP (`RegenerateBackupCodesCommandHandler.cs:73-79`); **missing** lock/lockout/rate-limit (`MFA-03`). |
| `PUT /account/security` (CIDR & Lockdown) | `UpdateAccountSecurityCommand` | Yes (`true`) | Anti-lockout CIDR check; Lockdown requires `"LOCKDOWN"`/username + revokes sessions/Sudo (`UpdateAccountSecurityCommandHandler.cs:121-208`). |
| `POST /account/governance/actions` | `CreateAccountGovernanceActionCommand` | Yes (`true`) | Sudo protected. |
| `POST /account/delegations/{id}/revoke` | `RevokeAccountDelegationCommand` | Yes (`true`) | Sudo protected. |
| `POST/DELETE /account/integrations/*` | `Create/DeleteAccountIntegrationItemCommand` | Yes (`true`) | Sudo protected. |
| `POST/PATCH /account/pats/*` | `Roll/UpdatePersonalAccessTokenCommand` | Yes (`true`) | Sudo protected. |
| `POST /account/deactivate` | `DeactivateAccountCommand` | Yes (`true`) | Sudo protected. |
| `POST /account/plan/actions` (Support PIN) | `CreateAccountPlanActionCommand` | **No** | **`SUDO-02`**: Support PIN rotation lacks Sudo. |
| `POST /admins/{id}/impersonate` | `ImpersonateAdminCommand` | Yes (`true`) | Enforces privilege ceiling + tenant active + blocks nested impersonation. |
| `POST /auth/admin/external-logins/initiate-link` | `InitiateAdminExternalLoginLinkCommand` | Yes (`true`) | Direct `/link` removed (`410 Gone`, `AdminAuthController.ExternalAndReset.cs:77-89`). |
| `DELETE /auth/admin/external-logins/{id}` | `UnlinkAdminExternalAccountCommand` | Yes (`true`) | Refuses removing sole auth method. |
| `POST /auth/admin/sessions/revoke-all` | `RevokeAllSessionsCommand` | Yes (`true`) | **Broken by `SESS-01`** (`CookieAuthMiddleware` wipes cookie on both 200 & 403!). |
| `DELETE /auth/admin/sessions/{id}` & `/account/sessions/{id}` | `RevokeSessionCommand` | **No** | **`SUDO-02` + `SESS-04`**: Un-Sudo'd & triggers account-wide cutoff. |
| `POST /admins/{id}/change-password` | `ChangeAdminPasswordCommand` | **No** | **`SUDO-02` + `MFA-06`**: Password + TOTP only, ignores Passkeys & Sudo. |
| `PUT /auth/admin/dossier` | `UpdateAccountDossierCommand` | **No** | **`SUDO-02`**: Email/username change gated by optional OTP only. |
| `POST /admins/transfer-protection` | `TransferProtectionCommand` | **No** | **`SUDO-02`**: Guardian transfer lacks Sudo. |
| `POST/PUT/DELETE /identity-providers` & `/oauth-applications/*` | `Create/Update/DeleteIdentityProvider*`, `*OAuthApplication*`, `RegenerateOAuthSecretCommand` | **No** | **`SUDO-02`**: SSO IdP trust & OAuth secret rotation lack Sudo. |

---

## 4. Sessions, Section 6 Cross-Flow Parity & Entitlement vs. Policy Conflicts

### 4.1 Verified Clean Controls

1. **Refresh Token Storage & Theft Protection:** `IdentityDbContext.HashRefreshTokensInTracker` (`IdentityDbContext.cs:195-221`) and `RefreshTokenRepository.HashToken` (`RefreshTokenRepository.cs:197-212`) transparently hash raw tokens with SHA-256 while skipping already-hashed 64-char hex strings. `RefreshTokenCommandHandler.cs:107-115` triggers `RevokeAccountSessionsAsync` upon detecting reuse of a rotated (`ReplacedByToken != null`) token, revoking all admin/user refresh tokens and writing `AccountRevocationCache`. `SessionIssuerService` enforces `AbsoluteExpiresAt` ceilings and prunes oldest tokens beyond `MaxConcurrentSessions` (`SessionIssuerServiceSecurityTests.cs:76-140`).
2. **SCRIBE-as-IdP (OIDC & SAML Server) Session & MFA Gate Parity:** Both `OidcServerController.SessionBinding.cs:11-43` and `SamlServerController.Helpers.cs:75-94` validate the `OidcSession` cookie against an active `RefreshToken` via `GetOidcIdentityQueryHandler.cs:66-235`, which rejects impersonated sessions, `MustChangePassword`, locked/deleted/inactive accounts, suspended tenants, and un-enrolled `Require2FA` principals (checking both `IsTwoFactorEnabled` and `AdminPasskey`).
3. **Strict Middleware Wall Ordering:** `SessionIssuerService.Admin.cs:80-107` and `.User.cs:64-79` enforce `MustChangePassword` before `mfa_enroll=true`, and `RequireMfaEnrollmentMiddleware.cs:24-41,107-178` permits `2fa/enable`, `2fa/confirm`, `passkeys/registration/*`, `/sudo/*`, `/passkeys/sudo*`, `/refresh`, and `/logout` so enrollment and Sudo are reachable without bypassing general API restrictions.

### 4.2 Verified Session, Cross-Flow & Entitlement Findings

#### `SESS-01` [High] — `CookieAuthMiddleware` Clears `scr_refresh_token` Cookie on `POST /api/v1/auth/admin/sessions/revoke-all` (Including Failed 403 Sudo Challenges)
- **Locations:**
  - `src/Host/API/Middleware/CookieAuthMiddleware.cs:57-71,125-146,339-348`
  - `src/Host/API/Controllers/Auth/AdminAuthController.cs:210-229`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/RevokeAllSessionsCommandHandler.cs:45-96`
  - Compare: `src/Host/API/Controllers/Identity/AccountController.SecurityAndSessions.cs:85-105`
- **Observed Defect:** `AdminAuthController.RevokeAllSessions` (`AdminAuthController.cs:210-229`) is designed to `"Revoke all sessions except the current one"`, and `RevokeAllSessionsCommandHandler.cs:66-85` explicitly preserves `request.CurrentRefreshToken` in the DB (`RevokeAllExceptAsync`) while calling `_revocationCache.MarkRevokedAsync` so that the caller's current device *"silently mints a fresh, post-mark access token on its next refresh instead of being logged out"*. However, `CookieAuthMiddleware.cs:70` includes `"/sessions/revoke-all"` in `CookieClearSuffixes`:
  1. On **200 OK**, `CookieAuthMiddleware.cs:140-146` calls `ClearRefreshTokenCookie(context)` right after `_next(context)` completes, deleting BOTH `scr_refresh_token` and `scr.oidc.session` (`CookieAuthMiddleware.cs:339-347`). As a result, when the caller's next API request receives 401 from `MarkRevokedAsync`, the browser has no refresh cookie to recover with, forcing a full logout while leaving an unrevoked active `RefreshToken` row orphaned in the database.
  2. On **non-200 failure** (specifically **`403 Identity.SudoRequired`** when the user first attempts `"Revoke other sessions"` before stepping up via Sudo!), `CookieAuthMiddleware.cs:140-146` does **not** check `context.Response.StatusCode == 200` and runs `ClearRefreshTokenCookie(context)` unconditionally—logging the user out merely for hitting a Sudo prompt.
- **Note on `/account/sessions/revoke-all`:** `AccountController.SecurityAndSessions.cs:88-105` intentionally passes `CurrentRefreshToken: null`, ignores `CookieAuthMiddleware` (because path starts with `/api/v1/account`, not `/api/v1/auth`), revokes all sessions including current, and calls `ClearLockdownSessionCookies()` only when `result.IsSuccess`.
- **Smallest Fix:** Remove `"/sessions/revoke-all"` from `CookieAuthOptions.CookieClearSuffixes` in `CookieAuthMiddleware.cs:70` (or only clear cookies on `/logout` when `StatusCode < 400`).
- **Required Test:** `CookieAuthMiddleware` integration test verifying `POST /api/v1/auth/admin/sessions/revoke-all` preserves `scr_refresh_token` on both `403 SudoRequired` and `200 OK` (while `POST /api/v1/auth/admin/logout` clears it).

#### `SESS-02` [High] — Entitlement vs. Security Policy Deadlock (`Identity.Require2FA` / `TenantSettings.Require2FA` = true While `Identity.2FA.Enabled` = false)
- **Locations:**
  - `src/Modules/Identity/Identity.Infrastructure/Providers/IdentityFeatureProvider.SecurityFeatures.cs:58-67,135-144`
  - `src/Modules/Entitlements/Entitlements.Infrastructure/Persistence/Seeding/EditionSeeder.cs:930-937,1698-1705`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SecurityPolicyService.cs:106-114`
  - `src/Modules/Identity/Identity.Application/Commands/Tenant/UpdateCurrentTenantSettingsCommandHandler.cs:145-146`
  - `src/Modules/Identity/Identity.Application/Commands/Tenant/UpdateTenantSettingsCommandHandler.cs:161-162`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Enable2FACommandHandler.cs:71-79`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/EnableUser2FACommandHandler.cs:59-70`
  - `src/Modules/Identity/Identity.Infrastructure/Services/SessionIssuerService.Admin.cs:96-107` & `.User.cs:78-79`
- **Observed Defect:** `Identity.2FA.Enabled` (`"false"` on Starter/Free editions in `EditionSeeder.cs:937,1705`) gates 2FA enrollment endpoints (`Enable2FACommand` / `EnableUser2FACommandHandler`), while `SecurityPolicyService.cs:113` sets `require2Fa = (settings?.Require2FA ?? false) || featureRequire2Fa` **without verifying `Identity.2FA.Enabled`**. Neither `UpdateCurrentTenantSettingsCommandHandler.cs:145-146` nor `UpdateTenantSettingsCommandHandler.cs:161-162` prevents enabling `TenantSettings.Require2FA = true` on an edition where `Identity.2FA.Enabled = false`.
- **Reproduction:** On a Starter/Free tenant (`Identity.2FA.Enabled = "false"`), tenant admin saves `Require2FA = true` via `UpdateCurrentTenantSettings`. Any non-enrolled user/admin logs in -> `SessionIssuerService` emits `mfa_enroll=true` -> `RequireMfaEnrollmentMiddleware` blocks all APIs except 2FA/Passkey setup -> `POST /auth/user/2fa/enable` and `POST /auth/admin/2fa/enable` fail with `403 feature.notAvailable`. End-users (who have no Passkey capability) enter a **100% permanent lockout**; admins are blocked from TOTP (`Confirm2FA` also blocks at `Confirm2FACommandHandler.cs:74-82`) and forced to use Passkeys if they have hardware capable of UV.
- **Smallest Fix:** Refuse saving `TenantSettings.Require2FA = true` when `Identity.2FA.Enabled` is `false` (unless a tenant/platform passkey alternative exists for admins only), and gate `SecurityPolicyService`'s `featureRequire2Fa` / `Require2FA` or `Enable*2FA` handlers consistently so mandatory MFA enrollment can never require a disabled feature.
- **Required Test:** Unit test in `SecurityPolicyServiceTests` / `UpdateCurrentTenantSettingsCommandHandlerTests` and `SessionIssuerServiceSecurityTests` asserting `Require2FA = true` cannot lock out a tenant when `Identity.2FA.Enabled == false`.

#### `SESS-03` [High] — Non-SuperAdmin Platform Admins (`TenantId == null`) Blocked From `Enable2FACommand` Despite Account UI Advertising `TwoFactorEnabled = true`
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Enable2FACommand.cs:14,26` (`IRequireFeature => "Identity.2FA.Enabled"`)
  - `src/Core/Core.Application/Behaviors/FeatureCheckBehavior.cs:58-90`
  - `src/Modules/Identity/Identity.Application/Services/AccountFeatureGateEvaluator.cs:19-30,73-75`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Confirm2FACommand.cs:11-21` & `Confirm2FACommandHandler.cs:74-82`
- **Observed Defect:** `AccountFeatureGateEvaluator` unconditionally returns `TwoFactorEnabled: true` for all Platform Admins (`isPlatformAdmin == true`, `lines 19-23, 73-75`), causing the Account Security Console to render 2FA setup. However, `Enable2FACommand` implements `IRequireFeature` (`"Identity.2FA.Enabled"`), and `FeatureCheckBehavior.cs:67-89` only bypasses `IRequireFeature` when `_currentUser.IsSystemProtectedAdmin` (`line 59`), `!_currentUser.TenantId.HasValue && _currentUser.IsSuperAdmin` (`line 67`), or `IsPlatformLevelFeature(...)` (`line 79` — currently only `"Identity.IdentityProviders"` and `"Catalog."`). Every non-SuperAdmin Platform Admin (`TenantId == null`, `IsSuperAdmin == false`) reaches line `85-89` and fails with `403 Forbidden("Tenant context is required for feature-gated requests.")`. Meanwhile, `Confirm2FACommand` does NOT implement `IRequireFeature`, and `Confirm2FACommandHandler.cs:74-82` allows `admin.TenantId == null`!
- **Smallest Fix:** Remove `IRequireFeature` from `Enable2FACommand` and handle the tenant feature check inside `Enable2FACommandHandler` using `admin.TenantId` (matching `Confirm2FACommandHandler.cs:74-82`), or add `"Identity.2FA.Enabled"` to platform-exempt features when `_currentUser.IsAdmin && !_currentUser.ClaimTenantId.HasValue`.
- **Required Test:** Pipeline/handler test showing a non-SuperAdmin Platform Admin (`TenantId == null`, `IsSuperAdmin == false`) can successfully execute `Enable2FACommand` through `FeatureCheckBehavior`.

#### `SESS-04` [Medium] — Single-Session Revocation Drops All Devices' Access Tokens & SignalR Audit Streams Account-Wide; Token Reuse Detection Lacks Audit Alert & SignalR Revocation
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/RevokeSessionCommandHandler.cs:96-102`
  - `src/Modules/Identity/Identity.Application/Commands/Auth/RefreshTokenCommandHandler.Revocation.cs:10-47`
  - Compare: `RevokeRefreshTokenCommandHandlerTests.cs:47,82` (per-device `jti` blacklisting on logout)
- **Observed Defect:**
  1. `RevokeSessionCommandHandler.cs:96-101` revokes a single `RefreshToken` row and immediately calls `_revocationCache.MarkRevokedAtAsync(request.AdminId, ...)` plus `_auditHubSubscriptions.RequestAdminRevocation(request.AdminId)`. Because `MarkRevokedAtAsync` sets an account-wide `IssuedAt < cutoff` cutoff (not bound to a device `jti`), revoking *one* stale device's session disconnects live SignalR streams and rejects active access tokens on **all** other active devices (including the caller's own session, forcing unnecessary silent refresh churn).
  2. Conversely, `RefreshTokenCommandHandler.Revocation.cs:10-47` (refresh-token reuse detection / suspected token theft) revokes all tokens and marks the cutoff cache, but **never writes an `IAuditService.LogSecurityEventAsync` theft alert** and **never calls `_auditHubSubscriptions.RequestAdminRevocation`**.
- **Smallest Fix:** Add `IAuditService.LogSecurityEventAsync` + `_auditHubSubscriptions.RequestAdminRevocation` to `RefreshTokenCommandHandler.Revocation.cs`; for single-session revocation (`RevokeSessionCommandHandler`), consider per-session JTI tracking if `RefreshToken` records are linked to active JWT JTIs, and document the cutoff blast radius clearly until per-session `sid` claims are emitted in `JwtService`.

#### `SESS-05` [Low] — `Disable2FACommandHandler` Omits Explicit `_sudoService.LockAsync` Call
- **Locations:**
  - `src/Modules/Identity/Identity.Application/Commands/Auth/Disable2FACommandHandler.cs:198-212`
  - Compare: `src/Modules/Identity/Identity.Application/Commands/Account/UpdateAccountSecurityCommandHandler.cs:204-208`
- **Observed Defect:** Unlike Emergency Lockdown (`UpdateAccountSecurityCommandHandler.cs:208`), `Disable2FACommandHandler` revokes all refresh tokens and calls `MarkRevokedAsync`, but does not explicitly call `_sudoService.LockAsync(admin.Id, ct)`. In normal operation, `MarkRevokedAsync` forces JWT refresh which rotates `jti` (orphaning the old Sudo ticket), so impact is minimal unless revocation cache fails.
- **Smallest Fix:** Inject optional `ISudoService?` into `Disable2FACommandHandler` and call `_sudoService.LockAsync(admin.Id, ct)` after revoking sessions.

### 4.3 Section 6 Cross-Flow Consistency Matrix

| Flow | Entry Handler / Controller | Health / Tenant / Lockout Gates | MFA (`HybridMfaPolicy`) | `MustChangePassword` & `RequireMfaEnrollment` | Session & Cookie Behavior |
|---|---|---|---|---|---|
| **Admin Password Login** | `AdminLoginCommandHandler.Authenticate.cs:158-200` | Active, Activated, `!Deleted`, `LockoutEnd`, Tenant active/suspended | `HybridMfaPolicy` (`IsTwoFactorEnabled` -> `TwoFactorPendingTicket`, `admin`) | Enforced in `SessionIssuerService.Admin.cs:75-107` | `CookieAuthMiddleware` moves `refreshToken` to `scr_refresh_token` |
| **User Password Login** | `UserLoginCommandHandler.cs:150-185` | Active, Activated, `!Deleted`, `LockoutEnd`, Tenant active/suspended | `User.IsTwoFactorEnabled` -> `TwoFactorPendingTicket` (`user`) | Enforced in `SessionIssuerService.User.cs:58-79`; deadlock if `SESS-02` | Same cookie middleware; `mcp` / `mfa_enroll` claims |
| **Admin Passkey Login** | `VerifyPasskeyAuthenticationCommandHandler.cs` / `.Verification.cs` / `.TokenIssuance.cs` | **Gap `PK-02`**: omits `admin.IsDeleted`; mutates passkey before tenant health | AAL2+ `(UP & UV)` sets `mfaSatisfied=true`, bypasses TOTP (`HybridMfaPolicy`) | Handled via `SessionIssuerService.Admin.cs:66-82` | Uses `CookieAuthMiddleware` (`/authentication/verify`) |
| **User Built-In Social (`ExternalLogin`)** | `ExternalLoginCommandHandler.cs` / `.SessionHelpers.cs:64-105` | `ValidateAccountEligibility` + verified email/subject binding | `IssueUserSessionAsync(EnforceMfaChallenge: true)` -> user ticket | Enforced via `SessionIssuerService.User.cs` | Admin linking blocked on `ExternalLogin` |
| **OIDC SP Callback & Workspace Selection** | `ProcessOidcCallbackCommandHandler.TokenIssuance.cs:29-156`, `CompleteOidcWorkspaceSelectionCommandHandler.cs:138-140` | Enforces role isolation, tenant/account health (see `IDENTITY_AS_BUILT_AUDIT.md` `GAP-01`/`GAP-04`) | Honors `TrustIdpMfa` / `MfaSatisfied` -> `HybridMfaPolicy` | `SessionIssuerService` enforces `MustChangePassword` & `mfa_enroll` | `CookieAuthMiddleware` extracts cookie on `/callback` & `/complete-workspace-selection` |
| **SAML SP Callback** | `AuthenticateExternalSamlUserCommandHandler.Sessions.cs:43-220`, `CompleteSamlLoginCommandHandler.cs` | Role isolation + active/suspended checks (see `GAP-04` for global admin email lookup) | Honors `provider.TrustIdpMfa` / `MfaSatisfied` -> `HybridMfaPolicy` | `SessionIssuerService` enforces `MustChangePassword` & `mfa_enroll` | Cookie middleware extracts on `/saml/callback` |
| **Magic Link / Phone OTP / QR Login** | `VerifyMagicLinkLoginCommandHandler.cs`, `VerifyPhoneOtpLoginCommandHandler.cs`, `CheckQrSessionStatusCommandHandler.cs` (`PasswordlessSessionIssuer.cs:86-122`) | Account & tenant gates checked before issuing | Magic Link & Phone OTP require 2FA (`secondFactorSatisfied=false`); QR approval trusts approving session (`secondFactorSatisfied=true`) | Enforced via `SessionIssuerService.Admin.cs` | Refresh cookie extracted on `/verify` (`CookieAuthMiddleware.cs:41`) |
| **Force Password Change** | `ForceChangePasswordCommandHandler.cs`, `ForceUserChangePasswordCommandHandler.cs` | Rejects impersonation, verifies `MustChangePassword == true`, validates password history/policy | Rotates session in-place; transitions `mcp=true` cleanly into `mfa_enroll=true` if `Require2FA` unmet | Explicitly advances `MustChangePassword -> RequireMfaEnrollment` | `CookieAuthMiddleware` updates refresh cookie on `/force-change-password` |
| **SCRIBE-as-IdP (OIDC `/connect/*` & SAML `/saml/sso`)** | `OidcServerController.cs` + `.SessionBinding.cs`, `SamlServerController.cs` + `.Helpers.cs`, `GetOidcIdentityQueryHandler.cs:66-235` | Validates `OidcSession` + live `RefreshToken` + `!IsDeleted` + `!Lockout` + active Tenant + **rejects impersonation** | Checks `IsTwoFactorEnabled` OR `AdminPasskey` if `Require2FA` | **Clean**: rejects bridging when `MustChangePassword` or `RequireMfaEnrollment` | Clears `OidcSession` cookie if `GetOidcIdentity` fails |
| **Tenant Switching & Platform SuperAdmin** | `TenantContextMiddleware.cs:43-100`, `SwitchTenantContextCommandHandler.cs:44-83` | Requires `tenants.drill_down` or `identity_context.switch` + active target tenant + membership/hierarchy grant | Uses caller's authenticated principal (`Sudo` stays bound to `jti` across `X-Tenant-Context`) | **`SUDO-04`**: `BiometricSudoVerify` reads drilled-down `_currentUser.TenantId` for lockout policy; **`SESS-03`**: non-SuperAdmin Platform Admin blocked from `Enable2FA` | Does not rotate JWT/Sudo on header switch (`X-Tenant-Context`) |

---

## 5. Unit & Integration Test Coverage Audit

### 5.1 What Is Well Tested (Verified Executed Logic vs Mocked Handlers)

- **Real Cryptography & DB Concurrency (`tests/Identity.Application.Tests/Fido2PasskeyServiceTests.cs`):** Tests real `Fido2` ES256 attestation & assertion, UV flag rejection (`350-373`), `0 -> 0` synced passkeys (`326-349`), clone regression `5 -> 4` & `5 -> 5` (`375-423`), userHandle mismatch (`425-449`), concurrent `ConsumeAtomicallyAsync` race (`498`), `ChallengeToken` binding (`602, 674`), and anonymous `InMemory` EF passkey login (`727`).
- **Sudo Security Engine (`tests/Identity.Application.Tests/Account/SudoEngineSecurityTests.cs`):** Tests missing `sid`/`jti` refusal (`113`), forged `StepUpToken` & cross-session/cross-admin replay rejection (`158`), issuance anti-downgrade (`311`), 5-failure lockout (`424`), WebAuthn Sudo ceremony & replay block (`481`), `LockSudo` (`679`), Emergency Lockdown (`802`), 4-category `ISovereignSudoProtectedCommand` reflection check (`1048`), and empty-factor SuperAdmin fallback (`1069`).
- **2FA, Policy, & Sessions (`TenantLockoutAndMfaHardeningTests.cs`, `ExternalAuthTicketAndMfaPolicyTests.cs`, `VerifyUser2FACommandHandlerTests.cs`, `SecurityPolicyServiceTests.cs`, `SessionIssuerServiceSecurityTests.cs`, `RevokeSessionCommandHandlerTests.cs`, `RevokeAllSessionsCommandHandlerTests.cs`, `RefreshTokenCommandHandlerTests.cs`, `RevokeRefreshTokenCommandHandlerTests.cs`, `TwoFactorAuthorizationRefusalTests.cs`):** Solid coverage of pending ticket isolation, lockout thresholds, backup code single-use & replay, `AbsoluteExpiresAt` non-extending rotation, and delegated RBAC checks.

### 5.2 Real Negative-Test Gaps Confirmed

1. **No test for `CookieAuthMiddleware` + `POST /api/v1/auth/admin/sessions/revoke-all`:** `RevokeAllSessionsCommandHandlerTests` only unit-tests the handler with `CurrentRefreshToken` passed directly, never testing the HTTP middleware pipeline (`SESS-01` went undetected).
2. **No test for TOTP replay at `61s–149s` inside `VerificationWindow(2, 2)`:** Existing replay tests invoke `CheckAndTrackTotpReplay` back-to-back within `<1s`, never exercising the `t + 65s` window gap (`MFA-01`).
3. **No tests for `Confirm2FACommandHandler` lockout/replay/rate-limit (`MFA-03`), `ConfirmUser2FACommandHandler` feature/audit/already-enabled (`MFA-05`), or cross-endpoint lock contention between `SudoService` and `Disable2FA` (`MFA-04`).**
4. **No test verifying `ValidateCurrentSessionElevationAsync` rejects `"password"` Sudo tickets after enrolling a Passkey or TOTP (`SUDO-01`).**
5. **No test for non-SuperAdmin Platform Admin `Enable2FACommand` through `FeatureCheckBehavior` (`SESS-03`) or `Require2FA = true && Identity.2FA.Enabled = false` deadlock (`SESS-02`).**
6. **No integration test verifying soft-deleted `AdminPasskey` re-registration uniqueness (`PK-01`), deleted `Admin` passkey verification (`PK-02` — `PasskeyHandlersTests` mocks repositories), or `BiometricSudoVerify` under `IsImpersonating = true` (`PK-03` — line `1898` only tests missing `jti`/`sid`).**

---

## 6. Recommended Smallest-Change Remediation Sequence

1. **P0 / Immediate Stability & Auth Integrity:**
   - Remove `"/sessions/revoke-all"` from `CookieAuthOptions.CookieClearSuffixes` in `CookieAuthMiddleware.cs:70` (`SESS-01`).
   - Prevent `Require2FA = true` entitlement/settings deadlock against `Identity.2FA.Enabled = false` (`SESS-02`) and fix `Enable2FACommand` `IRequireFeature` handling for non-SuperAdmin Platform Admins (`SESS-03`).
   - Re-check `EvaluateFactorPolicyAsync` inside `SudoService.ValidateCurrentSessionElevationAsync` (`SUDO-01`).
2. **P1 / Cryptographic & MFA Hardening:**
   - Close TOTP replay gap (`CheckAndTrackTotpReplay` / `matchedStep` across full `150s+` window, `MFA-01`), lock & replay-track `Confirm2FACommandHandler` and `RegenerateBackupCodesCommandHandler` with rate limiting (`MFA-03`), unify `TwoFactorAttemptLockHelper` lock keys (`MFA-04`), and harden `ConfirmUser2FACommandHandler` (`MFA-05`).
   - Encrypt `TwoFactorSecret` at rest & upgrade backup code entropy/salting (`MFA-02`).
3. **P2 / Passkey Lifecycle & Sudo Coverage Parity:**
   - Add filtered unique index on `AdminPasskeys.CredentialId` where `IsDeleted = 0` (`PK-01`), check `admin.IsDeleted` & tenant health before passkey signature verification/counter mutation (`PK-02`), fail fast on impersonation in `BiometricSudoVerifyCommandHandler` (`PK-03`), and add `ISovereignSudoProtectedCommand` to Support PIN rotation, `TransferProtectionCommand`, `RevokeSessionCommand`, IdP/OAuth secret/config mutations, and password/dossier mutations (`SUDO-02`).
4. **P3 / Hygiene & Observability:**
   - Align `UserVerification` (`required`) & wire `ChallengeTtlSeconds` (`PK-04`), fix `AdminPasskey.DeviceName` `[MaxLength(200)]` + localize Passkey/Sudo errors (`PK-05`), remove dead `[RequireSudoVerification]` (`SUDO-03`), fix `BiometricSudoVerify` lockout tenant lookup (`SUDO-04`), add theft audit/SignalR revocation on refresh reuse (`SESS-04`), and call `_sudoService.LockAsync` in `Disable2FACommandHandler` (`SESS-05`).
