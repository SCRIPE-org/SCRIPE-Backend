# SCRIPE Central Identity Federation & Account Security — Authentication E2E & Cross-Flow Verification Matrix

**Document Status:** Stage 6A Verified Release Certification Matrix  
**Branch:** `feat/central-identity-federation`  
**Verified Commits:**  
- **SCRIPE-Backend:** `3ee2f4b68`, `f7dbc3527`, `2dae3ceca`, `1aa94f191`, `cb373edb5`, `bdf37cfbc`, `74df9afd3`, `3b4a89d68`, `4c3692a07`, `71f31931c`, `4f18d1ce5`, `3a1a6a1ba`, `970806205`  
- **SCRIPE-Frontend:** `4cc3f586a`, `c473252e2`, `536a42b9a`, `2b5806c1b`, `dfe3c83cb`, `f564d9b48`, `a1d4caa7a`, `192dc7f4f`, `efb3876e0`, `a9748503c`  
- **SCRIPE-Dev-Tools:** `23abe79`  

**Cross-Reference Register:** [`AUTH_SECURITY_FINDINGS_AND_FIXES.md`](./AUTH_SECURITY_FINDINGS_AND_FIXES.md) (**45/45 items reconciled**)  
**Companion Architecture Docs:** [`IDENTITY_AS_BUILT_AUDIT.md`](./IDENTITY_AS_BUILT_AUDIT.md) · [`CENTRAL_FEDERATION_ARCHITECTURE_ADR.md`](./CENTRAL_FEDERATION_ARCHITECTURE_ADR.md)

---

## 1. Live Unmocked Playwright E2E Suite Inventory (`9/9` Passed)

Executed unmocked against live API (`http://localhost:5035`, `/health/ready` HTTP `200`, PostgreSQL `SCRIPE_UAT` with **15/15** Identity migrations applied) and live Next.js (`http://localhost:3000`), using Chrome DevTools Protocol (CDP) `WebAuthn` Virtual Authenticator (`ctap2`, `internal`, `hasResidentKey: true`, `hasUserVerification: true`, `isUserVerified: true`, `automaticPresenceSimulation: true`) and deterministic `psql.exe` snapshot/restore yielding clean post-run DB state (`0|f|t`).

### 1.1 `SCRIPE-Frontend/e2e/central-federation-and-account-security.spec.ts` (**4/4 Passed, `1.3m`**)

| Scenario # | Domain Coverage & Invariants Verified | Linked Item IDs | Key Live Assertions & Telemetry |
|---|---|---|---|
| **1** | **CDP WebAuthn Passkey Lifecycle** (`city.admin@scripe-dev.local`) | `PK-01`..`PK-05`, `SUDO-01`, `SUDO-02`, `GAP-05` | Enrolled platform resident key (`rp_id = "localhost"`, `registration_origin = "http://localhost:3000"`, UV enforced); signed out & completed passwordless passkey login; triggered Passkey-policy biometric Sudo (`sudo-panel-passkey`) on `PATCH /api/v1/auth/passkeys/{id}/name`; soft-deleted passkey (`is_deleted = true`); locked Sudo cleanly (`lock-sudo-security-btn`) and re-enrolled via active filtered unique index (`PK-01`) with `0` console/5xx errors. |
| **2** | **Security Vault 2FA Wizard, Session Revocation & Mandatory MFA Wall AR/RTL Mobile** (`city.admin`, `ahly.admin`) | `FE-CRIT-01`, `FE-HIGH-01`, `FE-HIGH-02`, `SESS-01`, `FE-HIGH-03`, `FE-MED-06`, `MFA-01`..`MFA-04` | Secondary isolated context session revoked via `POST /api/v1/auth/admin/sessions/revoke-all` (`401` on peer refresh) while caller survived hard reload (`3a1a6a1ba`, `970806205`); confirmed TOTP stayed open on `BACKUP` recovery step showing all 10 backup codes until clicking `Done` (`10 / 10` persisted on reload); `ahly.admin` (`mfa_enroll=true`) produced **zero `403` API failures** and passed Arabic RTL `390x844` horizontal overflow check (`assertNoHorizontalOverflow`). |
| **3** | **Global `<SudoVerificationModal />` (`SUDO-02`) & Toast-Free Cancellation** (`admin-seif@scripe.org`) | `SUDO-02`, `FE-MED-03`, `2b5806c1b`, `a1d4caa7a`, `efb3876e0` | Verified proactive/403 Sudo step-up across `/admins` (`Transfer Protection` on `opsadmin@scripe-dev.local`), `/settings/identity-providers` (toggle active switch on `microsoft` IdP), and `/account/security`; cancelling Sudo left switch state cleanly rolled back and asserted **zero** spurious error toasts (`assertNoSpuriousErrorToasts`). |
| **4** | **Central `/sso/continue`, SAML Error Safety, `/api/auth/session/*` Negative Guard, Split Logout & Cross-Tab Isolation** | `GAP-01`..`GAP-05`, `SEC-RELAY-01`, `FE-CRIT-02`, `FE-HIGH-04`, `FE-MED-05`, `970806205` | Verified `/sso/continue`, localized SAML `?error=account_locked`, and malformed `?error=%E0%A4%A` fallback banner; verified `GET` -> `405` (`Allow: POST`) and `Sec-Fetch-Site: cross-site` -> `403` (`cross_site_request_forbidden`) on `/api/auth/session/{establish,refresh,logout}`; verified foreign-tenant `BroadcastChannel` (`scr_auth`) `LOGOUT` ignored, same-principal logout propagated cross-tab while preserving `scr.oidc.session` under `logoutScope: "app"`, and explicit `logoutScope: "central"` expired `scr.oidc.session` (`Set-Cookie` deletion). |

### 1.2 `SCRIPE-Frontend/e2e/auth-security-and-recovery.spec.ts` (**5/5 Passed, `1.1m`**) — Track 1 Parity Suite

| Scenario # | Scenario Title Verified | Track 2 Parity Impact |
|---|---|---|
| **1** | Login, HttpOnly cookie parity, hard refresh persistence, logout revocation, and Pro tenant lockout | Preserved with `SESS-01`, `GAP-05` split logout, and `CookieAuthMiddleware` (`970806205`) |
| **2** | Forgot & Reset Password: uniform `202` acceptance, OTP inversion, `422` preserves OTP, reset success without auto-login, and `#token=` scrubbing | Zero regression across central federation updates |
| **3** | Authenticated profile change password (`/account/security`) performs in-place cookie rotation and survives hard reload | Updated in `a9748503c` for `SUDO-02` modal step-up (`submitSudoPassword`) and verified clean |
| **4** | Mandatory 2FA wall (`mfa_enroll=true`) blocks tenant dashboard bypass on Enterprise AHLY admin and verifies AR/RTL mobile responsiveness | Aligned with `FE-HIGH-03` zero-403 UI gating |
| **5** | Admin management dialog (`/admins`) enforces dynamic tenant password policy without hardcoded defaults | Verified clean alongside global `SudoVerificationModal` layout wiring |

---

## 2. Visual Screenshot Evidence Registry (Coordinator Brain `screenshots/`)

All 8 full-page Chromium captures passed visual inspection for layout, localization, contrast, BiDi/RTL isolation, and zero horizontal overflow (`390x844` mobile + `1440x900` desktop):

| Filename | Flow / State Captured | Viewport & Locale |
|---|---|---|
| `track2-01-passkey-enrolled-vault-en-desktop.png` | Passkey enrolled & visible in `/account/security` vault (`E2E Workstation Passkey`) | `1440x900` · EN |
| `track2-02-2fa-wizard-scan-en-desktop.png` | Security Vault 2FA wizard QR + Base32 manual setup step | `1440x900` · EN |
| `track2-03-2fa-wizard-backup-codes-en-desktop.png` | Security Vault 2FA wizard `BACKUP` recovery step staying mounted post-confirm (`FE-HIGH-01`) | `1440x900` · EN |
| `track2-04-account-sessions-revoke-others-en-desktop.png` | `/account/sessions` after `Revoke All Other Sessions` keeping active session (`SESS-01` / `FE-HIGH-02`) | `1440x900` · EN |
| `track2-05-mfa-enroll-wall-ar-rtl-mobile.png` | `ahly.admin` mandatory `mfa_enroll=true` vault (`FE-HIGH-03`, `FE-MED-06`) zero-403, `0` overflow | `390x844` · AR RTL |
| `track2-06-global-sudo-admins-cancel-en-desktop.png` | Global `<SudoVerificationModal />` on `/admins` `Transfer Protection` (`SUDO-02`) | `1440x900` · EN |
| `track2-07-global-sudo-identity-providers-en-desktop.png` | `/settings/identity-providers` toggle active state mutated after Sudo confirmation (`SUDO-02`) | `1440x900` · EN |
| `track2-08-saml-error-localized-en-desktop.png` | `/sso/saml/callback?error=account_locked` localized sign-in failure banner (`FE-HIGH-04`) | `1440x900` · EN |

---

## 3. All 12 Authentication Flows — Complete Cross-Layer Traceability Matrix

| # | Flow | Automated BE Coverage | Automated FE / E2E Coverage | Live Browser Status | Conditions / Boundaries |
|---|---|---|---|---|---|
| **1** | Admin Password Login | `SessionIssuerServiceSecurityTests.cs`, `TenantLockoutAndMfaHardeningTests.cs`, `SudoStepUpAndEntitlementDeadlockTests.cs` | `use-login-viewmodel.test.ts`, `auth-security-and-recovery.spec.ts` #1 | **VERIFIED** | `EnableCentralNativeAndPasskeyMigration: false` locked (Decision 2) |
| **2** | User Password Login | `ChangeAdminPasswordAndUserAuthParityTests.cs`, `OidcServerAndUserVerificationSecurityTests.cs`, `UserConfirmTwoFactorHardeningTests` | `AuthAccessibility.test.tsx`, `session-relay-routes.test.ts` (`principalType: "user"`) | **VERIFIED** | User-only mobile/Coach flows retain `TwoFactorPendingToken` contract |
| **3** | Admin Passkey Login (FIDO2/WebAuthn) | `PasskeyReRegistrationAndHealthTests.cs`, `PasskeyHandlersTests.cs`, `Fido2PasskeyServiceTests.cs`, `WebAuthnPolicyConfigurationTests.cs` (`94/94` Passkey suite) | `usePasskeyLoginViewModel.test.tsx`, `central-federation-and-account-security.spec.ts` #1 | **VERIFIED** | CDP virtual authenticator on `localhost`; Production `"admin.scripe.org"` + `"scripe.org"` dual-RP ready, central native login disabled per Decision 2 |
| **4** | External OIDC / OAuth2 Client (Inbound SP) | `OidcCentralCallbackAndSamlConfigTests.cs`, `OidcClientAndCallbackSecurityTests.cs`, `ExternalAuthHandoffAndSamlGuardTests.cs` | `CentralFederationRoutingAndRelay.test.tsx`, `SigninAndSsoHardening.test.tsx`, `central-federation-and-account-security.spec.ts` #4 | **BLOCKED (External Cloud IdPs)** | Code, PKCE, state/handoff & FE UI verified; real Google/Microsoft/GitHub browser login blocked pending external sandbox credentials (Decision 4) |
| **5** | External SAML 2.0 Client (Inbound SP) | `SamlProtocolServicesTests.cs`, `CompleteSamlLoginCommandHandlerTests.cs`, `AuthenticateExternalSamlUserCommandHandlerTests.cs`, `ExternalAuthHandoffAndSamlGuardTests.cs` | `CentralFederationRoutingAndRelay.test.tsx`, `central-federation-and-account-security.spec.ts` #4 (`?error=` + `/sso/continue`) | **BLOCKED (External Cloud SAML IdP)** | Protocol, cert pinning, atomic handoff & global SAML domain guard verified via unit/integration tests; real third-party IdP assertion blocked (Decision 4) |
| **6** | SCRIPE-as-IdP (OIDC `/connect/*` & SAML `/api/v1/auth/saml/sso`) | `OidcInteractiveUrlDecouplingTests.cs`, `OidcServerAndUserVerificationSecurityTests.cs`, `SamlControllersTests.cs` | `OAuthConsentView.test.tsx`, `useOAuthConsentViewModel.test.ts`, `CentralFederationRoutingAndRelay.test.tsx` | **VERIFIED (Protocol & UI)** | OpenIddict issuer/discovery/JWKS contracts unchanged; interactive redirect decoupled behind `DecoupleIdpInteractiveFrontendUrl` |
| **7** | MFA Lifecycle (TOTP, Backup Codes & Mandatory Wall) | `TotpReplayWindowAndLockingTests.cs`, `AdminTwoFactorRateLimitingTests.cs`, `RequireMfaEnrollmentMiddlewareTests.cs` | `AccountSecurityVaultAndMfaWall.test.tsx`, `PasswordChangeFormAndVault.test.tsx`, `central-federation-and-account-security.spec.ts` #2, `auth-security-and-recovery.spec.ts` #4 | **VERIFIED** | Encrypted `TwoFactorSecret` + HMAC backup codes preserve graceful legacy verification |
| **8** | Recovery, Magic Link, Phone OTP & QR Login | `PasswordRecoveryCommandHandlerTests.cs`, `QrLoginMfaEnrollmentTests.cs`, `PhoneVerificationPersistenceTests.cs` | `password-recovery.viewmodel.test.tsx`, `magic-link-callback.security.test.tsx`, `auth-security-and-recovery.spec.ts` #2 | **VERIFIED** | `QrSessionStatusResponse.RequireMfaEnrollment` synced (`FE-MED-01`) |
| **9** | Sudo Step-Up (`X-Sudo-Token` / `scripe_sudo_token`) | `SudoStepUpAndEntitlementDeadlockTests.cs`, `SudoCommandCoverageReflectionTests.cs`, `SudoPipelineAndLockoutIsolationTests.cs`, `SudoProtectedCommandsBehaviorTests.cs`, `SudoControllerCookieTests.cs` | `GlobalSudoLayouts.test.tsx`, `useGenericMutations.sudo.test.tsx`, `api-service-403-details.test.ts`, `SudoProtectedOperationsReadiness.test.tsx`, `central-federation-and-account-security.spec.ts` #1, #2, #3 | **VERIFIED** | Biometric passkey Sudo + password Sudo + `efb3876e0` retry expansion all live-verified |
| **10** | Multi-Tenant Workspace Selection & Discovery | `OidcClientAndCallbackSecurityTests.cs`, `ExternalAuthHandoffAndSamlGuardTests.cs` | `WorkspaceCard.test.tsx`, `CentralFederationRoutingAndRelay.test.tsx` | **VERIFIED (Single-domain/mocked IdP)** | **Follow-up Note (`#227`/`#228`):** Custom-domain + hybrid-2FA workspace continuation ordering flagged before enabling custom-domain relay for 2FA tenants |
| **11** | Tenant Context Switching (`X-Tenant-Context`) | `SudoPipelineAndLockoutIsolationTests.cs`, `GetTenantChildrenScopeAuthorizationTests.cs` | `SudoVerificationAndPrincipal.test.tsx`, `CentralFederationRoutingAndRelay.test.tsx` | **VERIFIED** | Lockout policy uses owner `admin.TenantId`; `activePrincipalKey` & `authBroadcast` isolate sibling tabs |
| **12** | Platform SuperAdmin, Delegated Admin & Entitlement vs Policy | `SudoStepUpAndEntitlementDeadlockTests.cs`, `AuthorizationGates.Tests` (`200/200`), `OwaspZeroTrustAuditRegressionTests.cs` | `route-guard.test.tsx`, `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #3 | **VERIFIED** | Non-SuperAdmin Platform Admin 2FA enrollment + Starter/Free `Require2FA` deadlock guard verified |

---

## 4. Complete 45-Item Findings Traceability Matrix

| Item ID | Severity | Resolution Commit(s) | Verification Evidence (Backend / Frontend / E2E) | Status |
|---|---|---|---|---|
| `GAP-01` | High | BE `74df9afd3` · FE `536a42b9a`, `f564d9b48` | `OidcCentralCallbackAndSamlConfigTests.cs`, `ExternalAuthHandoffAndSamlGuardTests.cs`, `CentralFederationRoutingAndRelay.test.tsx` | **CLOSED** |
| `SEC-FED-01` | Medium | BE `74df9afd3` · FE `f564d9b48` | `OidcCentralCallbackAndSamlConfigTests.cs` (`CodeVerifier` omitted from JSON when central callback enabled) | **CLOSED** |
| `GAP-02` | High | BE `3b4a89d68` | `DynamicVerifiedOriginCorsAndCsrfTests.cs`, `VerifiedOriginEvaluatorAndEvictionTests.cs` | **CLOSED** |
| `SEC-DOM-01` | High | BE `f7dbc3527` | `ExternalRedirectAndOriginHealthTests.cs` (active/non-suspended tenant + single-label subdomain) | **CLOSED** |
| `GAP-03` | High | BE `3b4a89d68` · FE `f564d9b48` | `OidcInteractiveUrlDecouplingTests.cs`, `session-relay-routes.test.ts`, `central-federation-and-account-security.spec.ts` #4 | **CLOSED** *(Custom-domain + 2FA follow-up tracked)* |
| `SEC-RELAY-01` | High | BE `3b4a89d68`, `970806205` · FE `f564d9b48` · CLI `23abe79` | `SessionRelayAuthenticatorAndCookieMiddlewareTests.cs`, `SecretValidationExtensionsTests.cs`, `session-relay-routes.test.ts`, `central-federation-and-account-security.spec.ts` #4 | **CLOSED** |
| `GAP-04` | High | BE `74df9afd3`, `970806205` · FE `f564d9b48` | `ExternalAuthHandoffAndSamlGuardTests.cs` (`TryAddAsync`, SHA-256 hash, global SAML discovery, `StaySignedIn`) | **CLOSED** |
| `SEC-SAML-01` | Medium | BE `74df9afd3` | `OidcCentralCallbackAndSamlConfigTests.cs`, `ExternalAuthHandoffAndSamlGuardTests.cs` | **CLOSED** |
| `GAP-05` | High | BE `cb373edb5`, `3b4a89d68` · FE `f564d9b48` | `SplitLogoutAndDualRpWebAuthnTests.cs`, `PasskeyStorageAndSchemaTests.cs`, `central-federation-and-account-security.spec.ts` #1, #4 | **CLOSED** *(Native/Passkey migration locked `false`)* |
| `PK-01` | High | BE `cb373edb5` (`SqlServer`, `PostgreSql`, `Oracle`) | `PasskeyReRegistrationAndHealthTests.cs`, `central-federation-and-account-security.spec.ts` #1 | **CLOSED** *(Live Oracle DDL verification pending)* |
| `PK-02` | Medium | BE `2dae3ceca`, `1aa94f191` | `PasskeyReRegistrationAndHealthTests.cs` (`IsDeleted` + tenant health pre-signature + full role graph) | **CLOSED** |
| `PK-03` | Medium | BE `2dae3ceca` | `PasskeyReRegistrationAndHealthTests.cs` (`BiometricSudoVerify` impersonation/admin fast-fail) | **CLOSED** |
| `PK-04` | Low | BE `71f31931c` | `WebAuthnPolicyConfigurationTests.cs` (`UserVerification="required"`, `ChallengeTtlSeconds`, fail-closed non-Dev origins) | **CLOSED** |
| `PK-05` | Low | BE `71f31931c`, `4f18d1ce5` | `PasskeyControllerRateLimitingTests.cs`, `PasskeyValidationAndLocalizationTests.cs` | **CLOSED** |
| `MFA-01` | High | BE `2dae3ceca` | `TotpReplayWindowAndLockingTests.cs` | **CLOSED** |
| `MFA-02` | High | BE `cb373edb5`, `bdf37cfbc` | `TotpReplayWindowAndLockingTests.cs` (encrypted `TwoFactorSecret` + keyed HMAC backup codes + legacy fallback) | **CLOSED** |
| `MFA-03` | High | BE `2dae3ceca` | `TotpReplayWindowAndLockingTests.cs`, `AdminTwoFactorRateLimitingTests.cs` | **CLOSED** |
| `MFA-04` | Medium | BE `2dae3ceca` | `TotpReplayWindowAndLockingTests.cs` (`TwoFactorAttemptLockHelper` shared lock) | **CLOSED** |
| `MFA-05` | Medium | BE `2dae3ceca` | `TotpReplayWindowAndLockingTests.cs` (`ConfirmUser2FACommandHandler` parity) | **CLOSED** |
| `MFA-06` | Medium | BE `bdf37cfbc` | `TotpReplayWindowAndLockingTests.cs` (passwordless SSO 2FA disable + password creation) | **CLOSED** |
| `SUDO-01` | High | BE `2dae3ceca` | `SudoStepUpAndEntitlementDeadlockTests.cs`, `central-federation-and-account-security.spec.ts` #1 | **CLOSED** |
| `SUDO-02` | Medium | BE `4c3692a07` · FE `2b5806c1b`, `a1d4caa7a`, `efb3876e0` | `SudoCommandCoverageReflectionTests.cs`, `SudoProtectedCommandsBehaviorTests.cs`, `GlobalSudoLayouts.test.tsx`, `central-federation-and-account-security.spec.ts` #3 | **CLOSED** |
| `SUDO-03` | Low | BE `71f31931c` | `SudoPipelineAndLockoutIsolationTests.cs` | **CLOSED** |
| `SUDO-04` | Low | BE `71f31931c` | `SudoPipelineAndLockoutIsolationTests.cs` (`admin.TenantId` lockout resolution) | **CLOSED** |
| `SESS-01` | High | BE `2dae3ceca`, `3a1a6a1ba`, `970806205` | `CookieAuthMiddlewareRevocationTests.cs`, `RevokeAllSessionsCommandHandlerTests.cs`, `central-federation-and-account-security.spec.ts` #2 | **CLOSED** |
| `SESS-02` | High | BE `2dae3ceca` | `SudoStepUpAndEntitlementDeadlockTests.cs` | **CLOSED** |
| `SESS-03` | High | BE `2dae3ceca` | `SudoStepUpAndEntitlementDeadlockTests.cs` | **CLOSED** |
| `SESS-04` | Medium | BE `bdf37cfbc`, `3a1a6a1ba` | `SessionRevocationAndTheftAlertTests.cs`, `RevokeSessionCommandHandlerTests.cs` | **CLOSED** |
| `SESS-05` | Low | BE `bdf37cfbc` | `TotpReplayWindowAndLockingTests.cs` (`LockAsync` on 2FA disable) | **CLOSED** |
| `FE-CRIT-01` | Critical | FE `4cc3f586a`, `c473252e2` | `PasswordChangeFormAndVault.test.tsx`, `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #2 | **CLOSED** |
| `FE-CRIT-02` | Critical | FE `f564d9b48` · BE `74df9afd3` | `CentralFederationRoutingAndRelay.test.tsx` | **CLOSED** |
| `FE-HIGH-01` | High | FE `4cc3f586a` | `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #2 (`BACKUP` step screenshot `track2-03`) | **CLOSED** |
| `FE-HIGH-02` | High | FE `4cc3f586a` · BE `2dae3ceca`, `3a1a6a1ba` | `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #2 (`track2-04`) | **CLOSED** |
| `FE-HIGH-03` | High | FE `4cc3f586a`, `c473252e2` | `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #2 (`track2-05`, zero 403s) | **CLOSED** |
| `FE-HIGH-04` | High | FE `192dc7f4f` | `SigninAndSsoHardening.test.tsx`, `central-federation-and-account-security.spec.ts` #4 (`track2-08` + `%E0%A4%A` guard) | **CLOSED** |
| `FE-HIGH-05` | High | FE `192dc7f4f` | `usePasskeyLoginViewModel.test.tsx` (UP-only passkey -> `Requires2FA` UI) | **CLOSED** |
| `FE-HIGH-06` | High | FE `536a42b9a`, `dfe3c83cb` | `SudoProtectedOperationsReadiness.test.tsx` (policy-driven Sudo + empty POST + logout/redirect) | **CLOSED** |
| `FE-HIGH-07` | High | FE `f564d9b48` | `CentralFederationRoutingAndRelay.test.tsx` (`/connect/authorize` re-auth round-trip) | **CLOSED** |
| `FE-MED-01` | Medium | BE `2dae3ceca` | `QrLoginMfaEnrollmentTests.cs` | **CLOSED** |
| `FE-MED-02` | Medium | FE `dfe3c83cb` | `AccountSecurityVaultAndMfaWall.test.tsx` | **CLOSED** |
| `FE-MED-03` | Medium | FE `dfe3c83cb`, `a1d4caa7a` | `SudoVerificationAndPrincipal.test.tsx`, `GlobalSudoLayouts.test.tsx`, `central-federation-and-account-security.spec.ts` #3 | **CLOSED** |
| `FE-MED-04` | Medium | FE `192dc7f4f` | `SigninAndSsoHardening.test.tsx`, `CentralFederationRoutingAndRelay.test.tsx` | **CLOSED** |
| `FE-MED-05` | Medium | FE `536a42b9a`, `f564d9b48` | `CentralFederationRoutingAndRelay.test.tsx` (`NEXT_PUBLIC_AUTH_URL` origin routing & removal of `sessionStorage` SSO state) | **CLOSED** |
| `FE-MED-06` | Medium | FE `dfe3c83cb` | `AccountSecurityVaultAndMfaWall.test.tsx`, `central-federation-and-account-security.spec.ts` #2 (`390x844` AR/RTL) | **CLOSED** |
| `FE-LOW-01` | Low | FE `dfe3c83cb`, `192dc7f4f` | `AccountSecurityVaultAndMfaWall.test.tsx`, `route-guard.test.tsx` | **CLOSED** |
