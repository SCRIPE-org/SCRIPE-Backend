# SCRIPE Account Security & Central Auth UI/UX Audit

**Document Status:** Verified Read-Only Code & Visual Investigation  
**Branch:** `feat/central-identity-federation` (`SCRIPE-Backend` + `SCRIPE-Frontend`)  
**Owner:** `fed-fe-security` (Frontend Account/Profile Security & Auth Routing Auditor)  
**Scope:**
1. All 9 Sovereign Account World pages (`/account/*`), `/change-password`, WebAuthn client services, Sudo verification, and visual inspection of post-remediation captures `10-account-security-mfa-enroll-wall-en-desktop.png` and `11-account-security-mfa-enroll-ar-rtl-mobile.png`.
2. Central Auth Routing, Federation callbacks (OIDC, OAuth2, SAML 2.0, SCRIPE-as-IdP `/authorize`), Passkey/QR/Phone-OTP/Magic-Link sign-in flows, `proxy.ts`, `RouteGuard`, `redirect-safety.ts`, `useTenantResolution`, cross-tab sync (`authBroadcast`), and live Backend controller/DTO contract parity.

---

## Executive Summary

Across the **Account World (`/account/*`)** and **Auth/Federation Frontend (`modules/shared/auth`)**, the MVVM layering (`View -> ViewModel -> Repository -> Service`), locale key parity (`profile`, `auth/core`, `account-setup` all verified `0` missing EN/AR keys), fail-closed PBAC `RouteGuard`, single-flight cookie refresh deduplication, and `X-Sudo-Token` 403-replay interception are well-structured.

However, deep code-to-backend contract verification uncovered **2 Critical**, **7 High**, **6 Medium**, and **1 Low** real defects — most notably:
1. **`useSecurityVaultViewModel` (`FE-CRIT-01`)** reads 2FA enabled state, backup code count, and password expiry from `GET /api/v1/account/dossier` (`AccountDossierDto` omits all of them) instead of `GET /api/v1/account/security` (`AccountSecurityDto`), leaving `isTwoFactorEnabled` permanently `false`, breaking TOTP management controls, and omitting the 2FA code input on `PasswordChangeForm` where `ChangeAdminPasswordCommandHandler` requires it.
2. **External SSO `?redirect=` Loss (`FE-CRIT-02`)** drops `?redirect=` across OIDC and SAML login round-trips (`SsoRepository.initiateLogin` omits query preservation; `ssoCallbackHandlers` reads `window.location.search` on `/sso/callback`), breaking deep links and SCRIPE-as-IdP `/oidc/login` federation resumes.
3. **Permanent Backup Code Loss (`FE-HIGH-01`)** in `TwoFactorWizardModal` because `confirm2FaMutation.onSuccess` sets `twoFaSetupData = null` and navigates away before the `BACKUP` step renders.
4. **"Revoke All Other Sessions" Logs Out Caller (`FE-HIGH-02`)**: `CookieAuthMiddleware` includes `"/sessions/revoke-all"` in `CookieClearSuffixes`, deleting `scr_refresh_token` even though `AdminAuthController` + `RevokeAllSessionsCommandHandler` explicitly exclude the current refresh token to keep the caller signed in.
5. **`mfa_enroll=true` Shell Degradation (`FE-HIGH-03`)**: Confirmed visually in screenshots `10` & `11` — un-gated requests to `/account/dossier`, `/account/preferences`, and `/auth/admin/external-logins` hit HTTP `403 MFA_ENROLLMENT_REQUIRED`, leaving the rail identity card stuck on grey skeletons and `ProfileTelemetryHud` mislabeling tenant admins as `"Platform Sovereign Scope"` with `0%` posture.
6. **Dropped SAML Errors (`FE-HIGH-04`), Passkey Hybrid 2FA Crash (`FE-HIGH-05`), Policy-Blind Account Deactivation (`FE-HIGH-06`), and `/authorize` `consent_ticket` Stripping (`FE-HIGH-07`)**.

---

## Severity Findings Register

### Critical

#### `FE-CRIT-01` — `useSecurityVaultViewModel` Reads 2FA & Password Expiry From `AccountDossierDto` Instead of `AccountSecurityDto`
- **Frontend:**
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/viewmodels/useSecurityVaultViewModel.ts:97-101, 223-224, 244-245` queries `profileRepo.getProfile()` (`GET /api/v1/account/dossier`) and derives `isTwoFactorEnabled: !!profile?.isTwoFactorEnabled`, `backupCodesRemaining: profile?.backupCodesRemaining ?? null`, `isPasswordExpired: !!profile?.isPasswordExpired`, and `passwordLastChanged: profile?.passwordLastChanged ?? null`. (Line `34` also declares an unused `status2fa` query key.)
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/data/mappers/SovereignAccountIdentityMapper.ts:187-217` correctly maps `isTwoFactorEnabled` (`:192`) and `backupCodesRemaining` (`:196`) from `GET /api/v1/account/security` into `SovereignSecuritySlice`, **but** `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/viewmodels/useSovereignSudoAndSecurityViewModel.ts:126-137` (`useAccountSecuritySliceViewModel`) omits both fields (and password-expiry fields) from the returned `security` object.
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/views/AccountSecurityView.tsx:201-209, 221-231` and `PasswordChangeForm.tsx:176-195` consume `vm.isTwoFactorEnabled` (`false`).
- **Backend Contract:**
  - `SCRIPE-Backend/src/Modules/Identity/Identity.Application/DTOs/Account/AccountDossierDto.cs:27-48` and `GetAccountDossierQueryHandler.cs:112-133` return profile dossier fields only — **zero** `isTwoFactorEnabled`, `backupCodesRemaining`, `passwordLastChangedUtc`, or `isPasswordExpired` fields exist on `AccountDossierDto`.
  - `SCRIPE-Backend/src/Modules/Identity/Identity.Application/DTOs/Account/AccountSecurityDto.cs:23-45` and `GetAccountSecurityQueryHandler.cs:196-218` return authoritative `IsTwoFactorEnabled`, `BackupCodesRemaining`, `PasswordLastChangedUtc`, `IsPasswordExpired`, and `DaysUntilPasswordExpiry`.
  - `SCRIPE-Backend/src/Modules/Identity/Identity.Application/Commands/Admin/ChangeAdminPasswordCommandHandler.cs:160-170, 214-215` enforces `ErrorCodes.TwoFactorCodeRequired` (`twoFactor.codeRequired`) whenever `targetAdmin.IsTwoFactorEnabled` is `true`.
- **Impact:** Admins with TOTP 2FA enabled perpetually see 2FA rendered as Disabled (cannot access **Disable 2FA** or **Regenerate Backup Codes**), `PasswordExpiryBanner` state is dead, and changing password on `/account/security` fails because `PasswordChangeForm` never renders the required 2FA input.
- **Target Fix:** Expose `isTwoFactorEnabled`, `backupCodesRemaining`, `passwordLastChangedUtc`, `isPasswordExpired`, and `daysUntilPasswordExpiry` from `AccountSecurityDto` via `useAccountSecuritySliceViewModel` (and/or map `GET /v1/auth/admin/2fa/status`) into `useSecurityVaultViewModel` and `AccountSecurityView`.

---

#### `FE-CRIT-02` — External OIDC & SAML SSO Flows Silently Drop `?redirect=` Across IdP Round-Trip
- **Frontend:**
  - `SCRIPE-Frontend/src/modules/shared/auth/core/data/repositories/SsoRepository.ts:28-57` hardcodes OIDC `redirectUri` to `${window.location.origin}/sso/callback` (`:29-30`) and SAML `redirectUri` to `${window.location.origin}/sso/saml/callback` (`:33-34`), ignoring `new URLSearchParams(window.location.search).get("redirect")`.
  - `SCRIPE-Frontend/src/modules/shared/auth/signin/src/presentation/utils/ssoCallbackHandlers.ts:106-112, 177-184` (`completeAdminLogin` / user SSO branch) and `SCRIPE-Frontend/src/modules/shared/auth/signin/src/presentation/viewmodels/useSsoCallbackHandler.ts:196-201` read `redirect` solely from the callback page's URL query (`window.location.search` / `searchParams?.get("redirect")`), where external IdPs return only `code` & `state`.
- **Backend Contract:**
  - `SCRIPE-Backend/src/Host/API/Controllers/Auth/OidcClientController.cs:94-118`, `SamlClientController.cs:78-96`, and `OidcLoginController.cs:133-140` (`spaLoginUrl = "{frontendUrl}/login?redirect=..."`): when a user reaches `/login?redirect=http://.../oidc/login?...` (OpenIddict / SAML SP IdP bridge) or `/login?redirect=/venue` and clicks an enterprise SSO button, `redirect` is discarded before leaving the SPA and never encoded into the server-side `ExternalAuthStateTicket` or returned in `SsoCallbackResult`.
- **Impact:** Deep-link redirects and third-party SP OAuth/SAML logins via SCRIPE-as-IdP fail to resume after external SSO authentication, landing the user on `/` instead. Under Central Auth (`https://auth.scripe.org`), `sessionStorage` is also isolated from tenant app origins, requiring server-side `ReturnPath` + `TargetTenantId` persistence inside the state/handoff ticket.

---

### High

#### `FE-HIGH-01` — `TwoFactorWizardModal` Unmounts Immediately After TOTP Confirm, Hiding Backup Codes Permanently
- **Frontend:**
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/viewmodels/useSecurityVaultViewModel.ts:143-150`:
    ```ts
    onSuccess: async () => {
      setTwoFaSetupData(null);
      invalidateContextAndSecurity();
      await finalizeMfaEnrollmentIfRequired();
    }
    ```
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/views/AccountSecurityView.tsx:254-260`: passes `isOpen={showTotpSection && !!vm.twoFaSetupData}`.
  - `SCRIPE-Frontend/src/modules/shared/profile/core/src/presentation/components/TwoFactorWizardModal.tsx:77-87, 96`: `handleVerify` awaits `onConfirm(totpCode.trim())` and then calls `setCurrentStep("BACKUP")`, but line `96` (`if (!setupData) return null;`) immediately unmounts the dialog before the `BACKUP` panel renders. During `mfa_enroll=true`, `finalizeMfaEnrollmentIfRequired()` also navigates away (`router.replace("/")`) immediately.
- **Impact:** Newly generated one-time recovery codes are never visible, copyable, or downloadable at enrollment time. Keep `twoFaSetupData` alive until the user dismisses the `BACKUP` step, and defer `finalizeMfaEnrollmentIfRequired()` to the `BACKUP` step's completion/close action.

---

#### `FE-HIGH-02` — "Revoke All Other Sessions" Clears Caller's `scr_refresh_token` Cookie and Forces Self-Logout
- **Frontend:** `AccountSessionsView.tsx:130-150`, `RevokeOtherSessionsDialog.tsx`, `useSessionsFleetViewModel.ts:51-56`, `SecurityRepository`, and `profile.endpoints.ts:14` call `POST /api/v1/auth/admin/sessions/revoke-all` (`Revoke All Other Sessions`). Separately, `useSessionsFleetViewModel.ts:45-55` invalidates only `sessionsFleetKeys.list()` and does not invalidate `sovereignAccountKeys.sessions()` or `sovereignAccountKeys.context()`.
- **Backend Contract Mismatch:**
  - `SCRIPE-Backend/src/Host/API/Controllers/Auth/AdminAuthController.cs:213-229` & `RevokeAllSessionsCommandHandler.cs:66-85` deliberately preserve the caller's refresh token via `RevokeAllExceptAsync(request.AdminId, request.CurrentRefreshToken ?? "", ...)` and call `_revocationCache.MarkRevokedAsync(request.AdminId, ct)` so the caller's current browser silently mints a fresh access token via `/refresh` on its next request (`RevokeAllSessionsCommandHandler.cs:81-84`).
  - **Defect:** `SCRIPE-Backend/src/Host/API/Middleware/CookieAuthMiddleware.cs:70, 140-146` lists `"/sessions/revoke-all"` in `CookieClearSuffixes = { "/logout", "/sessions/revoke-all" }`, calling `ClearRefreshTokenCookie(context)` right after `AdminAuthController.RevokeAllSessions` returns!
- **Impact:** Deleting `scr_refresh_token` while `_revocationCache.MarkRevokedAsync` invalidates the caller's access token causes the caller's very next request to fail `/refresh` with 401 and log out the user who just clicked "Revoke All Other Sessions". (`/api/v1/account/sessions/revoke-all` in `AccountController.SecurityAndSessions.cs:88-105` is the distinct endpoint intended to revoke **all** sessions including current via `ClearLockdownSessionCookies()`.)

---

#### `FE-HIGH-03` — `mfa_enroll=true` Wall Renders Blank Rail Skeleton, Misleading `0%` / `"Platform Sovereign Scope"` HUD & Un-gated 403 Requests
- **Visual Evidence Verified (`10-account-security-mfa-enroll-wall-en-desktop.png`, `11-account-security-mfa-enroll-ar-rtl-mobile.png`):**
  - Topbar avatar shows `AE`, yet the left `ProfileRailSidebarCard` renders a permanent grey circular skeleton + two text skeleton bars above `In Session / Active` (`في الجلسة / نشط`).
  - `ProfileTelemetryHud` displays `"Platform Sovereign Scope"` (`نطاق المنصة السيادي`), `0% Security Posture Needs Attention`, and `0 Sessions Workstation Active` even when the account is a tenant admin with non-zero security posture.
- **Root Cause (FE + BE):**
  - `SCRIPE-Backend/src/Host/API/Middleware/RequireMfaEnrollmentMiddleware.cs:33-41, 74-100`: when claim `mfa_enroll=true`, `ReadOnlyBootstrapPatterns` allows `GET` ONLY to `auth/(admin|user)/principal`, `account/security`, `auth/passkeys`, `auth/(admin|user)/2fa/status`, `auth/(admin|user)/password-policy`, and `customization/resolve`. It blocks `GET /api/v1/account/dossier`, `GET /api/v1/account/context`, `GET /api/v1/account/preferences`, `GET /api/v1/auth/admin/external-logins`, `POST /api/v1/auth/admin/external-logins/initiate-link`, `POST /api/v1/admins/{id}/change-password`, and `PUT /api/v1/account/security` with `403 MFA_ENROLLMENT_REQUIRED`.
  - `SCRIPE-Frontend/src/app/(account)/account/layout.tsx:55-58` runs `useProfileDossierViewModel()` unconditionally (403 on `GET /v1/account/dossier` -> `profile = undefined`), while `useAccountContextSliceViewModel()` IS gated (`enabled: !requireMfaEnrollment` at `useSovereignContextAndDossierViewModel.ts:58` -> `accountContext = undefined`).
  - `ProfileRailLayout.tsx:69-80` & `ProfileRailSidebarCard.tsx:143-158` never fall back to `useAppStore((s) => s.user)` (`firstName`, `lastName`, `username`, `profileImageUrl` already hydrated from `/principal` and used in `src/app/(account)/layout.tsx:106`).
  - `ProfileTelemetryHud.tsx:104-110` renders `t("profile.hud.noOrganizationScoped")` (`"Platform Sovereign Scope"`) whenever `principalContext` is undefined, and computes `securityScore` (`0%`) without reading `security?.securityPostureScore`.
  - `SCRIPE-Frontend/src/app/(account)/layout.tsx:109` (`useAccountPreferencesSliceViewModel()` -> `useSovereignWorkstationSlicesViewModel.ts:19-22`) and `useExternalLoginsViewModel.ts:44-47` fire un-gated requests that 403 on every page load during `mfa_enroll=true`.
  - `AccountSecurityView.tsx:184, 212-242` renders Enterprise SSO linking, `PasswordChangeForm` (`ProfileService.ts:53-55` also pre-fetches 403 `DOSSIER` before calling 403 `CHANGE_PASSWORD`), CIDR allowlist updates, and Emergency Lockdown as interactive controls even though `RequireMfaEnrollmentMiddleware` rejects all of them with 403 until MFA enrollment finishes.

---

#### `FE-HIGH-04` — SAML ACS Failure Redirects (`?error=<code>` on `/login`) Are Silently Dropped by `useLoginViewModel`
- **Backend:** `SCRIPE-Backend/src/Host/API/Controllers/Auth/SamlClientController.Helpers.cs:59-63` redirects non-linking SAML login failures (`no_linked_account_saml`, `account_locked`, `account_deactivated`, `sso_subject_mismatch`, `saml_callback_failed`) to `{origin}/login?error=<code>`.
- **Frontend:** `SCRIPE-Frontend/src/modules/shared/auth/signin/src/presentation/viewmodels/use-login-viewmodel.ts:26-30` reads only `email`, `reset`, `_tenant`, and `redirect` from `searchParams`; `git grep 'get("error")'` across `src/modules/shared/auth/` confirms zero handling anywhere in the sign-in flow. Users bounce back to `/login` with no alert explaining why SAML sign-in failed.

---

#### `FE-HIGH-05` — Passkey Authentication Missing Hybrid 2FA Handling (`Requires2FA` + `TwoFactorPendingToken`)
- **Backend:** `VerifyPasskeyAuthenticationCommandHandler.Verification.cs:147-201` marks `mfaSatisfied = false` when authenticator User Verification (`UV`) is absent (e.g., UP-only security key). When hybrid MFA requires a second factor, `VerifyPasskeyAuthenticationCommandHandler.TokenIssuance.cs:114-127` returns HTTP 200 `TokenResponse` with `AccessToken: ""` (`null!`), `Requires2FA: true`, and `TwoFactorPendingToken`.
- **Frontend:**
  - `AuthTypes.ts:164-176` (`PasskeyAuthVerifyResult`) declares `requires2FA?: boolean` but omits `twoFactorPendingToken` and `staySignedIn`.
  - `LoginFormRouter.tsx:157-165` renders `<PasskeyPrompt>` without passing `onTwoFactorRequired` (unlike `PhoneOtpForm` at `:152`).
  - `usePasskeyLoginViewModel.ts:121` passes `verifyResult` to `completeTokenLogin` (`useTokenLogin.ts:45-93`), which writes an empty access token, hits 401 on `authRepository.getCurrentPrincipal()`, catches the error, clears tokens, and resets back to `/login`.

---

#### `FE-HIGH-06` — `AccountDeactivateDialog` Hardcodes TOTP Sudo Verification & Strands Deactivated Admins Without Logout
- **Frontend:**
  - `AccountDeactivateDialog.tsx:114-128, 157` forces a 6-digit `totpCode` input (`sudoCode.trim().length < 6`).
  - `useSovereignContextAndDossierViewModel.ts:30-48` unconditionally calls `securityRepository.verifySudoStepUp({ method: "totp", totpCode })`, sends `{ sudoCode }` to `POST /v1/account/dossier/deactivate`, and in `onSuccess` (`:44-47`) only calls `markLocked()` and invalidates `dossier` — **never invoking `useAppStore.getState().logout()` or navigating to `/login`**.
- **Backend Contract:**
  - `AccountController.Dossier.cs:167-186` accepts **no request body** (`DeactivateAccount(CancellationToken ct)`), enforces `ISovereignSudoProtectedCommand` (`DeactivateAccountCommand.cs:13-27`) via the active `MandatoryFactorPolicy` (so `PasskeyRequired` admins are blocked by the hardcoded TOTP input), and `DeactivateAccountCommandHandler.cs:115-138` revokes all refresh tokens, triggers `_revocationCache.MarkRevokedAsync`, revokes SignalR, and calls `ClearLockdownSessionCookies()`.
- **Impact:** Policy-incompatible Sudo UX and a broken post-deactivation UI state leaving the admin stranded on `/account/dossier` with revoked credentials.

---

#### `FE-HIGH-07` — `/authorize` Consent Screen Deletes `consent_ticket` Before `/login` Round-Trip, Causing 403 `Forbid` on Consent Submit
- **Backend:** `OidcServerController.cs:182-206, 216-227` and `OidcServerController.Helpers.cs:11-43` require a valid encrypted `consent_ticket` form field on `POST /connect/authorize` whenever `oauthApp.RequireConsent` is `true`, otherwise returning `Forbid("OidcSession")`.
- **Frontend:** `SCRIPE-Frontend/src/modules/admin/identity/oauth-apps/src/presentation/viewmodels/useOAuthConsentViewModel.ts:90-101, 136-140`: when `isAuthenticated` is `false` in `localStorage` (e.g., subdomain or cleared storage while API `OidcSession` cookie exists), `redirectToLogin()` runs `sanitizedParams.delete(OIDC_KEYS.CONSENT_TICKET)` and navigates to `/login?redirect=/authorize?...`. After login, the user returns directly to `/authorize?...` (instead of `/connect/authorize?...`) **without** `consent_ticket`, so clicking **Allow access** submits an empty `consent_ticket` and triggers `403`.

---

### Medium

#### `FE-MED-01` — `QrSessionStatusResponse` Omits `RequireMfaEnrollment`
- **Backend:** `QrSessionStatusResponse.cs:17-30` & `CheckQrSessionStatusCommandHandler.cs:210-223` serialize `MustChangePassword` (`:222`) from `tokens` (`TokenResponse`) but **omit** `RequireMfaEnrollment`.
- **Frontend:** `AuthService.ts:387` and `useQrSignInViewModel.tsx:145` expect `result.requireMfaEnrollment`, causing QR sign-in for MFA-mandatory tenants to enter `/` instead of `/account/security?mfa_enroll=true` until a subsequent API request triggers `403 MFA_ENROLLMENT_REQUIRED`.

#### `FE-MED-02` — `EmergencyLockdownDialog` Swallows All Errors (`catch {}`) & Closes Mid-Flight
- **Frontend:** `EmergencyLockdownDialog.tsx:44-57` wraps `await onConfirmLockdown()` in `try { ... } catch {}` (dropping Sudo cancellation, 403, 429, or network errors silently — `useSecurityVaultViewModel.ts:184-187` and `useSessionsFleetViewModel.ts:59-62` expose no error field either) and passes `onOpenChange={handleClose}` unconditionally so Escape/backdrop dismisses the modal while `isLockingDown` is active.

#### `FE-MED-03` — Passkey Delete/Rename Rely on 403 Replay & Surface Hardcoded English Cancellation Message
- **Backend:** `RemovePasskeyCommand.cs:11-18` and `RenamePasskeyCommand.cs:12-19` both require strict step-up (`ISovereignSudoProtectedCommand`, `EnforceStrictStepUp => true`).
- **Frontend:** `useSecurityPasskeyActions.ts:69-80` & `SecurityRepository.ts:130-136` omit proactive `ensureSudoElevation()` / `X-Sudo-Token` headers. When `api.service.ts:395-426` intercepts `403 Identity.SudoRequired` and the user cancels `SudoVerificationModal`, `useSudoStore.ts:185` rejects with hardcoded English `"Sudo verification was cancelled."`, which `PasskeyRenameDeleteModals.tsx:96-119` renders inside `role="alert"` instead of ignoring cancellation like `isSudoCancelledError` in `useExternalLoginsViewModel.ts:95,110`.

#### `FE-MED-04` — Unhandled Promise Rejections on SSO Unlink + Workspace Picker / Callback Inconsistencies
- `EnterpriseSsoProviderTile.tsx:168-171` & `OrphanedExternalLoginTile.tsx:80-83` invoke `await onDisconnect(...)` (`unlinkAsync`) in `onClick` without `try/catch`, producing unhandled promise rejections when `unlinkAsync` throws (e.g., last sign-in method blocked or Sudo cancelled; though `unlinkMutation.onError` toasts separately).
- `SsoCallbackContent.tsx:137` and `PhoneOtpForm.tsx:46` pass `onUnlock={async () => {}}` (no-op stub) to `PostCredentialWorkspaceSelector` instead of wiring locked-workspace unlock or hiding lock interaction.
- `useSsoCallbackHandler.ts:114-150` rejects `result.type === "user"` after multi-workspace selection (`unsupportedAccountType`), whereas direct OIDC callback (`ssoCallbackHandlers.ts:164-190`) handles `result.type === "user"`.

#### `FE-MED-05` — Central Identity Origin Readiness Gaps (`useTenantResolution`, `redirect-safety`, `sessionStorage` Keys, Dead `410` Endpoint)
- **Central Auth Host Detection (`useTenantResolution.ts:44-61`):** `isPlatformDomain()` checks only `DEV_DOMAINS` (`localhost`, `127.0.0.1`, `0.0.0.0`, `[::1]`) and `process.env.NEXT_PUBLIC_APP_URL`. On a distinct central auth origin (e.g., `https://auth.scripe.org`), `isPlatformDomain("auth.scripe.org")` returns `false` unless updated, triggering `GET /customization/resolve?domain=auth.scripe.org` -> 404 -> fail-closed `TenantNotFoundView` (`LoginView.tsx:144-149`).
- **Cross-Subdomain Redirect Allowlist (`core/common/redirect-safety.ts:110-134`):** `isSafeRedirectTarget()` allows only `window.location.origin` or configured backend API resume paths (`/connect/authorize`, `/oidc/login`, `/api/v1/auth/saml/sso`). Redirecting back from central `https://auth.scripe.org` to verified tenant domains (`https://ahly.scripe.org/...` or verified custom domains) will be rejected without tenant-origin validation.
- **Origin-Bound `sessionStorage` (`SsoRepository.ts:53-75`, `useExternalLoginsViewModel.ts:71-82`):** `sso_linking`, `sso_linking_origin`, `sso_provider_id`, `sso_state`, and `sso_code_verifier` are inaccessible across origins when callback lands on `https://auth.scripe.org/sso/callback` or backend `GET /api/v1/auth/oidc/callback` (cross-reference `IDENTITY_AS_BUILT_AUDIT.md` `GAP-01`).
- **Dead `410 Gone` Linking Method (`AuthService.ts:158-166`, `AuthRepository.ts:305-313`, `ImpersonationRepository.ts:92-100`, `auth-core.endpoints.ts:58-60`):** `linkExternalLogin` still points to `POST /v1/auth/admin/external-logins/link`, which returns HTTP `410 Gone` (`AdminAuthController.ExternalAndReset.cs:77-89`). Additionally, `useIntegrationsFederationViewModel.ts:103-118` fetches `/v1/auth/admin/external-logins` even though `AccountIntegrationsView` never renders `externalLogins`.

#### `FE-MED-06` — Visual, Mobile (`390x844`), Arabic RTL BiDi, and Keyboard/Dialog A11y Defects
- **Missing `dir="ltr"` / `<bdi dir="ltr">` in Arabic RTL (Confirmed in Screenshot `11`):**
  - `TrustedCidrAddForm.tsx:71-75`: `addCurrentIpBtn` renders `إضافة عنواني الحالي (::1/128)` without `<bdi dir="ltr">` around CIDR text.
  - `TrustedCidrSubnetRow.tsx:45-47`: `{subnet.cidr}` lacks `dir="ltr"`.
  - `EnterpriseSsoProviderTile.tsx:137`: `provider.linkedEmail` lacks `dir="ltr"`.
  - `TwoFactorWizardStepPanels.tsx:90, 153`: `manualEntryKey` and `#totp-input` lack `dir="ltr"`; `#totp-input` also lacks `inputMode="numeric"`.
  - `TwoFactorBackupStepPanel.tsx:51`: backup-code grid lacks `dir="ltr"`.
- **Mobile (`390px`) Flex Wrapping:** `EmergencyLockdownShieldCard.tsx:25` uses `flex flex-row items-center justify-between` without `flex-wrap` or `sm:flex-row`, cramping text and button on mobile (visible in Screenshot `11`).
- **Dialog & Keyboard/Clipboard Robustness:**
  - `TwoFactorWizardModal.tsx:99` and `EmergencyLockdownDialog.tsx:57` pass `handleClose` directly to `<Dialog onOpenChange={handleClose}>` instead of `(open) => !open && handleClose()`.
  - `TwoFactorWizardStepPanels.tsx:153` and `EnrollPasskeyStepPanels.tsx:165-179` (`#passkey-name` also lacks `maxLength={100}`) are not wrapped in `<form onSubmit>`, breaking Enter submission.
  - `TwoFactorWizardModal.tsx:50-60` calls `navigator.clipboard.writeText(...)` without `await` or `try/catch`, toggling `copied` state optimistically even if clipboard access rejects.

---

### Low / Cleanup

#### `FE-LOW-01` — Minor Secondary Page & Contract Cleanup Items
- `AccountNotificationsView.tsx:52, 88-98`: `desktopEnabled` is stored only in `React.useState(false)` (ephemeral per mount; never persisted in `UpdateAccountNotificationsRequest`).
- `AccountPlanView.tsx:41-50`: during `mfa_enroll=true`, `principalContext` is undefined and `isLoadingContext` is `false`, so `PlatformAdmin` users skip the `/account/dossier` redirect and render a 403 `AccountSliceErrorState`.
- `ProfileInfoEditForm.tsx:122`: hardcoded `"SuperAdmin"` fallback string when `adminTypeName` is empty instead of localized `t(...)`.
- `ProfileService.ts:36`: unused `uploadAvatar` uses FormData field `"file"` instead of `"image"` expected by `AccountController.Dossier.cs:70` (`ProfileRepository.ts:71` correctly sends `"image"`).
- `route-guard.tsx:114`: `MFA_ENROLL_ALLOWED_ROUTES` includes `"/logout"`, which has no matching `src/app/**/logout/page.tsx` or manifest entry in `app-route-manifest.ts` (logout uses `useAuthLogout` directly).

---

## Account World (`/account/*`) 9-Page + `/change-password` Matrix

| Route | Primary View / ViewModel | Backend Endpoints | Verified Status & Key Defects |
|---|---|---|---|
| `/account/dossier` | `AccountDossierView` (`useProfileDossierViewModel`, `useAccountDossierSliceViewModel`) | `GET/PUT /v1/account/dossier`, `POST/DELETE /v1/account/dossier/avatar`, `POST /v1/account/dossier/verify-email`, `GET /v1/account/dossier/export`, `POST /v1/account/dossier/deactivate` | Core profile, avatar upload (`"image"`), optimistic `RowVersion`, OTP identity-change verification, and JSON export work. **`FE-HIGH-06`**: `AccountDeactivateDialog` forces TOTP code + fails to log out/redirect after deactivation. `FE-LOW-01`: `"SuperAdmin"` fallback. |
| `/account/security` | `AccountSecurityView` (`useSecurityVaultViewModel`, `useAccountSecuritySliceViewModel`, `useExternalLoginsViewModel`) | `GET/PUT /v1/account/security`, `GET /v1/account/dossier`, `GET/POST/DELETE/PATCH /v1/auth/passkeys*`, `POST /v1/auth/admin/2fa/*`, `POST /v1/admins/{id}/change-password`, `GET/POST/DELETE /v1/auth/admin/external-logins*`, `GET/POST /v1/auth/sudo/*` | **`FE-CRIT-01`** (2FA/expiry read from dossier), **`FE-HIGH-01`** (backup codes lost on unmount), **`FE-HIGH-03`** (`mfa_enroll=true` rail skeleton, `0%`/HUD, un-gated 403s), **`FE-MED-02`**, **`FE-MED-03`**, **`FE-MED-04`** (SSO unlink unhandled rejection), **`FE-MED-06`** (RTL CIDR/email BiDi, lockdown mobile header, Enter/clipboard). |
| `/account/sessions` | `AccountSessionsView` (`useSessionsFleetViewModel`, `useSovereignSessionsSlice`, `SovereignSessionRadar`) | `GET /v1/auth/admin/sessions`, `DELETE /v1/auth/admin/sessions/{id}`, `POST /v1/auth/admin/sessions/revoke-all`, `GET /v1/account/sessions`, `POST /v1/account/sessions/{id}/ping`, `PUT /v1/account/security` | Single-session revocation, current-session badge protection, and latency radar ping work cleanly. **`FE-HIGH-02`**: `revoke-all` clears caller's `scr_refresh_token` cookie; **`FE-MED-02`**: lockdown modal swallows errors; `sessions` slice cache not invalidated on revoke. |
| `/account/governance` | `AccountGovernanceView` (`useAccountGovernanceSliceViewModel`) | `GET /v1/account/governance`, `POST /v1/account/governance/actions`, `DELETE /v1/account/governance/delegations/{id}`, `GET /v1/account/colleagues` | Clean delegation lifecycle (create, colleague lookup, revoke) with Sudo step-up, break-glass policy view, and RBAC permission provenance graph. |
| `/account/activity` | `AccountActivityView` (`useAccountActivitySliceViewModel`) | `GET /v1/account/activity` | Clean server-side pagination, search/category/outcome filters, CSV/JSON sanitized export, and forensic payload drawer. |
| `/account/plan` | `AccountPlanView` (`useAccountPlanSliceViewModel`) | `GET /v1/account/plan`, `POST /v1/account/plan/actions` | Quota bars, feature entitlements, Support Verification PIN reveal/rotation, and upgrade requests match backend DTOs. **`FE-LOW-01`**: `mfa_enroll=true` shows 403 error state for PlatformAdmin instead of redirecting. |
| `/account/notifications` | `AccountNotificationsView` (`useAccountNotificationsSliceViewModel`) | `GET/PUT /v1/account/notifications`, `POST /v1/account/notifications/test` | Channel rule matrix (including `isCriticalLocked`), quiet-hours persistence with `RowVersion`, and test alert dispatch work cleanly. **`FE-LOW-01`**: `desktopEnabled` toggle is local ephemeral state only. |
| `/account/preferences` | `AccountPreferencesView` (`useAccountPreferencesSliceViewModel`, `useStartupLandingCatalogViewModel`, `useWorkspaceStartPagesViewModel`) | `GET/PUT /v1/account/preferences`, `GET /v1/menus/navigation/landing-catalog`, `PUT/DELETE /v1/account/preferences/workspace-entries/{key}` | Serialized auto-save, theme/density/locale sync, keyboard shortcuts, saved presets, and per-workspace start pages verified clean (`mfa_enroll=true` calls `GET /account/preferences` un-gated in outer `(account)/layout.tsx` -> 403 noted in `FE-HIGH-03`). |
| `/account/integrations` (+ `/new`, `/[id]`) | `AccountIntegrationsView`, `PatCreatePageView`, `PatDetailPageView` (`useIntegrationsFederationViewModel`) | `GET/POST /v1/account/integrations`, `PATCH/DELETE /v1/account/integrations/pats/{id}`, `POST /v1/account/integrations/pats/{id}/roll` (+ redundant `/v1/auth/admin/external-logins`) | PAT creation, one-time secret modal, scope catalog filtering, CIDR restrictions, Sudo-gated Roll/Revoke, and quota telemetry verified clean. Minor: redundant `external-logins` query in `useIntegrationsFederationViewModel.ts:103-112`. |
| `/change-password` | `ForceChangePasswordView` (`useForceChangePasswordViewModel`) | `POST /v1/auth/admin/force-change-password`, `GET /v1/auth/admin/password-policy` | Clean dynamic policy checklist, optional 2FA input when enabled, in-session JWT/cookie rotation, and sequential chaining into `/account/security?mfa_enroll=true` or `/` verified clean. |

---

## Live Backend-vs-Frontend Endpoint Contract Parity Summary

| Flow | Frontend Caller | Backend Endpoint / Handler | Contract Parity Result |
|---|---|---|---|
| **Dossier & Avatar** | `ProfileRepository.ts:55-78` | `AccountController.Dossier.cs` | Clean (`image` multipart field, `imageUrl`, `RowVersion`, `adminId`). `ProfileService.ts:36` dead method uses `"file"`. |
| **Account Deactivation** | `AccountDeactivateDialog` + `useSovereignContextAndDossierViewModel.ts:30-48` | `AccountController.Dossier.cs:167-186` + `DeactivateAccountCommand` | **Mismatch (`FE-HIGH-06`)**: FE forces TOTP sudo code + omits post-deactivation logout/redirect; BE expects policy-driven Sudo & no body. |
| **Security Vault vs Dossier** | `useSecurityVaultViewModel.ts:97-101, 223-245` | `GetAccountDossierQueryHandler` vs `GetAccountSecurityQueryHandler` | **Mismatch (`FE-CRIT-01`)**: FE reads 2FA & password expiry from `/account/dossier` where those fields do not exist. |
| **Revoke All Other Sessions** | `useSessionsFleetViewModel.ts:51-56` -> `POST /auth/admin/sessions/revoke-all` | `AdminAuthController.cs:213-229` + `CookieAuthMiddleware.cs:70,140-146` | **Mismatch (`FE-HIGH-02`)**: Handler preserves caller refresh token; middleware deletes `scr_refresh_token` cookie on `"/sessions/revoke-all"`. |
| **Passkey Login** | `usePasskeyLoginViewModel.ts` + `LoginFormRouter.tsx:157-165` | `PasskeyController.cs:109-161` + `VerifyPasskeyAuthenticationHandler` | **Gap (`FE-HIGH-05`)**: UP-only passkey can return `requires2FA + twoFactorPendingToken`; FE routes into `completeTokenLogin` -> 401 -> `/login`. |
| **Passkey Management (Account)** | `SecurityRepository.ts:95-136` + `useSecurityPasskeyActions.ts` | `PasskeyController.cs:52-100, 229-283` | `registration/begin`, `registration/complete` match; delete/rename miss proactive Sudo (`FE-MED-03`). |
| **External SSO Login & Link** | `SsoService.ts` + `SsoRepository.ts` + `useExternalLoginsViewModel.ts` | `OidcClientController.cs`, `SamlClientController.cs`, `AdminAuthController.ExternalAndReset.cs` | **Gaps (`FE-CRIT-02`, `FE-HIGH-04`, `FE-MED-05`)**: `?redirect=` lost across OIDC/SAML; SAML `?error=` ignored on `/login`; dead `linkExternalLogin` -> `410`; `sessionStorage` origin-bound. |
| **OIDC Consent (`/authorize`)** | `useOAuthConsentViewModel.ts` + `AuthService.ts:109-153` | `OidcServerController.cs` + `OidcLoginController.cs` | **Gap (`FE-HIGH-07`)**: `redirectToLogin()` deletes `consent_ticket` before `/login?redirect=/authorize?...` -> 403 `Forbid` on consent submit. |
| **QR Cross-Device Sign-In** | `useQrSignInViewModel.tsx:130-147` + `AuthService.ts:376-402` | `QrLoginController.cs` + `CheckQrSessionStatusCommandHandler.cs` | **Mismatch (`FE-MED-01`)**: `QrSessionStatusResponse` omits `RequireMfaEnrollment` field consumed by FE. |
| **Magic Link & Phone OTP** | `useMagicLinkCallbackViewModel.ts`, `usePhoneOtpViewModel.ts`, `AuthService.ts` | `MagicLinkController.cs`, `PhoneOtpLoginController.cs` | Core token/workspace-selection/hybrid-2FA contracts aligned (`onUnlock` stub in `PhoneOtpForm.tsx:46` is no-op). |
| **Admin Password Reset** | `PasswordResetService.ts` + `useRecoveryStepActions.ts` | `AdminAuthController.ExternalAndReset.cs:123-218` | Aligned (`request-password-reset` 202, `verify-reset-otp` + `resetGrantToken` + `workspaces` + `passwordPolicy`, `reset-password` 204). |
| **Account Setup (`/setup-account`)** | `AccountSetupService.ts` + `account-setup.endpoints.ts` | `AccountSetupController.cs:45-118` | Aligned (`validate`, `custom-fields`, `activate`). |

---

## Flows Verified Clean

1. **Bilingual EN/AR Dictionary Parity Across Auth & Account Modules:** Direct automated comparison confirmed `0` missing/extra keys in `profile.en.ts`/`profile.ar.ts`, `auth.en.ts`/`auth.ar.ts`, and `account-setup.en.ts`/`account-setup.ar.ts`.
2. **`RouteGuard` Tier 0 Gate Ordering & Fail-Closed PBAC (`SCRIPE-Frontend/src/core/providers/route-guard.tsx:350-470`):** Precedence cleanly enforces `PendingPayment` -> `mustChangePassword` (`/change-password`) -> `requireMfaEnrollment` (`/account/security?mfa_enroll=true`) -> `canAccessPage()` fail-closed PBAC -> dynamic navigation & tenant/platform/feature entitlement gates.
3. **Single-Flight Refresh Token Rotation (`SCRIPE-Frontend/src/modules/shared/auth/core/data/repositories/AuthRepository.ts:221-249`):** `this.refreshPromise` deduplicates concurrent `/refresh` requests on cold page reload and broadcasts rotated access tokens across tabs via `authBroadcast.broadcastTokenRefreshed`.
4. **Cross-Tab Logout & Impersonation Synchronization (`SCRIPE-Frontend/src/core/common/broadcast-auth.ts:62-106`, `src/modules/shared/auth/di.ts:106-110`):** `authBroadcast.onLogout` clears `localStorage`, resets `useSudoStore` and `usePatOneTimeSecretStore` inside `clearAllLocalStorage()`, clears `useAppStore` and TanStack `queryClient`, and preserves `auth-storage-cleanup` isolation of `tenant_context` except on explicit logout/login mount.
5. **Pre-Hydration Proxy (`SCRIPE-Frontend/src/proxy.ts:29-57`) & Open-Redirect Filtering (`SCRIPE-Frontend/src/core/common/redirect-safety.ts:80-253`):** Properly blocks `//`, `%5c`, backslashes, and control characters; preserves safe deep-link targets on `/login?redirect=...` and `/forgot-password` -> `/login` context links (`buildAuthContextUrl`).
6. **Tenant Resolution Fail-Closed Isolation (`useTenantResolution.ts:154-162`, `LoginView.tsx:144-149`):** Explicitly rejects failed or 404 tenant domain / `?_tenant=` lookups with `TenantNotFoundView` rather than leaking platform SSO providers onto tenant sign-in pages.
7. **`ForceChangePasswordView` In-Session Rotation & MFA Chaining:** Handles dynamic policy validation, 2FA code entry when enabled, cookie/JWT replacement via `CookieAuthMiddleware`, and sequential progression to `mfa_enroll=true` or `/` without forcing manual re-login.
8. **Single-Session Protection & Revocation (`AccountSessionsView` + `SessionCard` + `RevokeSessionCommandHandler`):** Prevents self-revocation of the active session card and isolates latency telemetry (`SovereignSessionRadar`) cleanly.
9. **Sovereign Account Consoles (`/account/governance`, `/account/activity`, `/account/notifications`, `/account/preferences`, `/account/integrations`):** Backend commands/queries, optimistic `RowVersion` concurrency recovery (`invalidateOnConcurrencyConflict`), PAT one-time secret lifecycle with `X-Sudo-Token`, and RBAC provenance graph operate cleanly end-to-end (aside from the minor `FE-LOW-01` items noted above).
