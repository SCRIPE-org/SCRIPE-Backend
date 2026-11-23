# SCRIPE Central Identity Federation & Account Security — Security Regression & Verification Report

**Document Status:** Stage 6A Final Verification Summary  
**Branch:** `feat/central-identity-federation`  
**Audit Register:** [`AUTH_SECURITY_FINDINGS_AND_FIXES.md`](./AUTH_SECURITY_FINDINGS_AND_FIXES.md) (**45 Findings: 2 Critical, 22 High, 15 Medium, 6 Low**)  
**Matrix Cross-Reference:** [`AUTHENTICATION_E2E_MATRIX.md`](./AUTHENTICATION_E2E_MATRIX.md)

---

## 1. Executive Closure Summary

All **45 verified security and UX defects** across central federation (`GAP-01`..`GAP-05`, `SEC-*`), backend passkeys/TOTP/Sudo/sessions (`PK-*`, `MFA-*`, `SUDO-*`, `SESS-*`), and frontend account/auth (`FE-*`) have been implemented across **SCRIPE-Backend**, **SCRIPE-Frontend**, and **SCRIPE-Dev-Tools** (`23abe79`), reviewed by `@sec-architect` and `@be-reviewer` / `@fe-reviewer`, and verified through static gates, unit/integration suites, and live unmocked Chromium Playwright E2E testing (**9/9** passing scenarios across both suites).

Three additional real runtime regressions uncovered by live Playwright execution against `SCRIPE_UAT` (`:5035` + `:3000`) were fixed and re-verified before sign-off:
1. **`4f18d1ce5` (`SCRIPE-Backend`):** Removed invalid property validation targets on positional record ctor parameters in Passkey DTOs for .NET 10 MVC model-binding compatibility.
2. **`3a1a6a1ba` (`SCRIPE-Backend`):** Updated `RevokeAllSessionsCommandHandler` to revoke peer sessions per JTI rather than issuing a blanket user-wide revocation stamp, preserving the excluded active caller session across hard browser reloads.
3. **`970806205` (`SCRIPE-Backend`):** Updated `CookieAuthMiddleware` so silent `/refresh`, `/api/v1/auth/sso/handoff`, and `/complete-workspace-selection` preserve the central `OidcSession` cookie while app-local `/logout` honors `logoutScope`.
4. **`efb3876e0` (`SCRIPE-Frontend`):** Expanded `api.service.ts` forced Sudo step-up recovery triggers to cover `Identity.SudoRevokedOrExpired`, `Identity.SudoPolicyDowngradeRefused`, and `Identity.SudoTokenInvalid`.

---

## 2. Verified Verification Runs & Telemetry

| Gate / Test Suite | Scope | Command / Context | Verified Outcome |
|---|---|---|---|
| **Backend Compilation** | Full monorepo solution | `scripe build backend --quiet` | **90/90 projects `100% HEALTHY` (0 errors)** |
| **Backend Clean Architecture** | Clean-Architecture, DI, Domain-First (`BE-036`) & Identity rules (`BE-037..039`) | `scripe arch-check --target backend --json` | **Score `94` (`0` critical)** |
| **API Unit Tests** | Middleware, security policies, controllers, session relay, dynamic CORS/CSRF | `API.UnitTests` (post-`970806205`) | **702/702 passed** |
| **Authorization Gates Tests** | Endpoint authorization & refusal invariants | `AuthorizationGates.Tests` | **200/200 passed** |
| **Identity Application Tests** | Protocol, crypto, Sudo, TOTP, SAML/OIDC handoff (`!~RespectMax300Lines`) | `Identity.Application.Tests` | **1,379/1,379 passed** (`4` pre-existing skipped) |
| **Targeted Passkey Regression** | Registration, assertion, health, filtered index, localization & rate limits | `Passkey` test filter | **94/94 passed** |
| **Targeted Session Revocation** | Per-session JTI revocation & caller retention | `RevokeAllSessions\|RevokeSession` | **9/9 passed** |
| **Identity EF Migrations** | Multi-DB (`SqlServer`, `PostgreSql`, `Oracle`) + live `SCRIPE_UAT` PG | `AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage` | **15/15 applied cleanly on `SCRIPE_UAT`** |
| **Frontend TypeScript Check** | Full Next.js + App Router + Relay + E2E specs | `pnpm --dir SCRIPE-Frontend exec tsc --noEmit` | **Exit `0` (0 errors)** |
| **Frontend Build** | Production Next.js compilation | `scripe build frontend --quiet` | **208/208 routes `100% HEALTHY`** |
| **Frontend Architecture Check** | Strict 5-layer MVVM, `@core/ui/*`, Domain-First Naming (`FE-034`) | `scripe arch-check --target frontend --json` | **Score `92` (`0` critical)** |
| **Frontend Vitest Suite** | Auth, profile security, Sudo layouts, session relay routes | Full Vitest run + `api-service-403-details.test.ts` | **63/63 files (`385/385` tests)** + **`20/20`** (`api-service-403-details`) |
| **Live Unmocked Playwright E2E** | Live `:5035` + `:3000` + PostgreSQL `SCRIPE_UAT` + CDP Virtual WebAuthn | `central-federation-and-account-security.spec.ts` + `auth-security-and-recovery.spec.ts` | **9/9 passed** (**4/4** in `1.3m` + **5/5** in `1.1m`; DB restored `0\|f\|t`) |

---

## 3. OWASP ASVS v5.0.0 & Security Control Verification Summary

1. **Authentication & Credential Storage (`ASVS 6.2`–`6.8`):**
   - `TfaService` enforces encrypted `TwoFactorSecret` storage (`admins`/`users.two_factor_secret` widened `100 -> 512`) with legacy plaintext migration-safe read fallback, keyed HMAC-SHA256 high-entropy backup codes, and extended anti-replay tracking (`>= 180s` / matched RFC 6238 step + unified `TwoFactorAttemptLockHelper`) (`MFA-01`..`MFA-06`).
   - `Confirm2FA` & `RegenerateBackupCodes` enforce distributed lock, `LockoutEnd`, failure counting, replay tracking, and `[EnableRateLimiting("Login")]` parity (`MFA-03`).
   - `AdminPasskey` supports soft-delete credential re-registration via filtered unique index (`PK-01`), rejects soft-deleted/suspended principals pre-signature (`PK-02`), defaults `UserVerification = "required"`, binds configurable `ChallengeTtlSeconds = 300`, fails closed on empty non-Dev WebAuthn origins (`PK-04`), and records `RpId` (`'admin.scripe.org'` backfilled) + `RegistrationOrigin` (`GAP-05`, `cb373edb5`).
2. **Session Management, Cookies & CSRF/CORS (`ASVS 3.3`–`3.5`, `7.1`–`7.6`):**
   - `DynamicVerifiedCorsPolicyProvider` and `CsrfMiddleware` evaluate `IVerifiedOriginEvaluator` against active, verified, non-deleted, non-suspended `TenantDomain` records (`SEC-DOM-01` -> `GAP-02`) with synchronous eviction (`TenantOriginEvictionHelper`). Never emits wildcard `*`.
   - `SessionRelayAuthenticator` secures Next.js custom-domain `/api/auth/session/{establish,refresh,logout}` routes via canonical HMAC-SHA256 signature (`ts`, `nonce`, `bodySha256`, `clientIp`), `<= 30s` clock skew, `60s` atomic nonce single-use cache, `Sec-Fetch-Site` Fetch Metadata checks, strict `Origin` matching, `Cache-Control: no-store`, and `__Host-scripe_refresh_token` (`SameSite=Lax; HttpOnly; Secure`) (`GAP-03`, `SEC-RELAY-01`).
   - Split logout (`logoutScope: "app"` default vs `"central"`) separates app session revocation from `scr.oidc.session` termination (`GAP-05`, `970806205`).
3. **Federation & Authorization (`ASVS 8.2`–`8.4`, `10.2`–`10.7`):**
   - Central `GET /api/v1/auth/oidc/callback` consumes server-only `CodeVerifier`/`ExternalAuthStateTicket` without echoing `CodeVerifier` to browser JS (`GAP-01`, `SEC-FED-01`).
   - `ExternalAuthHandoffTicket` uses SHA-256 hashed cache keys (`auth:ext-handoff:{sha256}` + atomic `TryAddAsync` claim), `CryptographicOperations.FixedTimeEquals` on `State`, sanitized relative `ReturnPath`, `StaySignedIn`, and server-authoritative `Purpose` (`GAP-04`).
   - SAML Production startup checks (`CentralFederationSecretValidator.cs`) fail closed without explicit `Saml:SpBaseUrl` and `Saml:IdpEntityId`, and Global SAML (`TenantId == null`) restricts unlinked cross-tenant email auto-linking to active verified `TenantDomain` ownership (`SEC-SAML-01`).
   - `ISovereignSudoProtectedCommand` + `SudoService` policy anti-downgrade validation (`SUDO-01`, `SUDO-02`) protect account mutations, IdP configurations, OAuth secrets, `TransferProtection`, `RevokeSession`, and `RotateSupportPin` consistently with FE Sudo modals (`efb3876e0`).

---

## 4. Known Guardrails, Follow-Ups & Intentional Locks

1. **Architecture Decision 2 Lock (`INTENTIONAL`):** `Authentication:CentralFederation:EnableCentralNativeAndPasskeyMigration` is strictly **`false`** across `appsettings.json`, `appsettings.Production.json`, `appsettings.Development.json`, and all environment templates. Native password & passkey login remains anchored on existing origins until the `"scripe.org"` RP ID migration window is scheduled.
2. **Decision 4 External Cloud IdPs (`BLOCKED — External Configuration Required`):** Live cloud IdP sign-in (Google, Microsoft Entra ID, GitHub, Apple, Facebook, external SAML IdPs) remains unexecuted in browser UAT because zero real non-production IdP credentials or SAML IdP certificates exist locally (`IDENTITY_AS_BUILT_AUDIT.md §5`).
3. **Custom-Domain + Hybrid 2FA Follow-Up (`NON-BLOCKING FOR SAME-SITE` / `REQUIRED BEFORE CUSTOM-DOMAIN 2FA ROLLOUT`):** Verified in `#227`/`#228` (`CompleteOidcWorkspaceSelectionCommandHandler.Helpers.cs:48–86`, `useSsoCallbackHandler.ts:134–158`, `AdminAuthController.TwoFactorAndSecurity.cs:73–93`): completing workspace selection or direct 2FA (`Verify2FACommand`) after SSO currently resolves `ReturnOrigin` relay *before* evaluating `requires2FA`, and `Verify2FACommandHandler` does not mint a post-2FA `ExternalAuthHandoffTicket` back to a custom domain. Restrict `EnableCustomDomainFirstPartySessionRelay` to non-2FA custom-domain tenants (or add post-2FA handoff issuance) prior to enabling custom-domain relay for hybrid-2FA tenants.
4. **Live Oracle DDL Verification (`CARRIED` from `#200`/`#228`):** `Oracle/20261123164600_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs:73` uses `CASE WHEN "IS_DELETED" = 0 THEN "CREDENTIAL_ID" END` function-based unique index syntax; run against a live Oracle container prior to Oracle production deployment.
