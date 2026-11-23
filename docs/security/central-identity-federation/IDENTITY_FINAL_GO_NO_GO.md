# SCRIPE Central Identity Federation & Account Security — Final Go / No-Go Sign-Off

**Document Status:** Stage 6A Final Release Readiness Verdict  
**Branch:** `feat/central-identity-federation`  
**Owner:** `fed-architect` (Compiled from verified Track 2 Stages 1–5 evidence)  
**Verified Monorepo Commits:**  
- **SCRIPE-Backend:** `3ee2f4b68`..`970806205` (includes Stage 5 runtime fixes `4f18d1ce5`, `3a1a6a1ba`, `970806205`)  
- **SCRIPE-Frontend:** `4cc3f586a`..`a9748503c` (includes Stage 5 Sudo retry fix `efb3876e0` and live E2E specs `a9748503c`)  
- **SCRIPE-Dev-Tools:** `23abe79`  

---

## 1. Release Gate Scorecard

| Quality / Security Gate | Result | Threshold | Status |
|---|---|---|---|
| **Backend Build (`scripe build backend`)** | `90/90` projects (`0` errors) | `100% HEALTHY` | **PASS** |
| **Frontend Build (`scripe build frontend`)** | `208/208` routes (`0` errors) + `tsc` `0` | `100% HEALTHY` | **PASS** |
| **Architecture Gates (`scripe arch-check`)** | BE `94` (`0` critical) · FE `92` (`0` critical) | `0` critical violations | **PASS** |
| **Backend Unit & Security Suites** | `API.UnitTests` `702/702` · `AuthorizationGates.Tests` `200/200` · `Identity.Application.Tests` `1,379/1,379` (`4` pre-existing skipped) · `Passkey` `94/94` · `RevokeAllSessions\|RevokeSession` `9/9` | `0` failures | **PASS** |
| **Frontend Unit & Relay Suites** | `63/63` Vitest files (`385/385` tests) + `api-service-403-details.test.ts` `20/20` | `0` failures | **PASS** |
| **Live Unmocked Chromium Playwright E2E** | `9/9` passed (`central-federation-and-account-security.spec.ts` `4/4` in `1.3m` + `auth-security-and-recovery.spec.ts` `5/5` in `1.1m`); `8` screenshots inspected; PG `SCRIPE_UAT` restored (`0\|f\|t`) | `0` failures, `0` 5xx, clean DB | **PASS** |
| **PostgreSQL Multi-DB Migrations** | `15/15` Identity migrations verified on `SCRIPE_UAT` | Clean `Up()`/`Down()` parity | **PASS** *(Oracle DDL flagged below)* |
| **45-Item Security Findings Register** | `45/45` closed (`2` Critical, `22` High, `15` Medium, `6` Low) + `@sec-architect` / `@be-reviewer` / `@fe-reviewer` sign-off | All Critical/High closed | **PASS** |
| **Decision 2 Native/Passkey Migration Lock** | `EnableCentralNativeAndPasskeyMigration: false` locked in `appsettings.json`, `appsettings.Production.json`, `appsettings.Development.json`, and all templates | Explicitly `false` | **VERIFIED LOCKED** |
| **Decision 4 Real Cloud IdPs (External)** | Zero real Google/Entra/GitHub/Apple/Facebook/SAML sandbox credentials exist locally | N/A (`External Config Required`) | **BLOCKED — External Configuration Required** |

---

## 2. Scoped Go / No-Go Release Decisions

| Deployment Target / Capability | Decision | Justification & Conditions |
|---|---|---|
| **Core Account Security, Passkeys (`admin.scripe.org`), TOTP/Backup Crypto, Sudo Step-Up, `mfa_enroll=true` UI & Split Logout** | **GO (PRODUCTION READY)** | Verified by `702/702` API tests, `1,379/1,379` Identity tests, `385/385` FE tests, `200/200` auth gates, and `9/9` unmocked live Chromium E2E tests (`track2-01`..`track2-08`). |
| **Central Federation on `*.scripe.org` (`auth.scripe.org`, `GET /oidc/callback`, SHA-256 `sso/handoff`, OpenIddict UI Decoupling, Dynamic Verified CORS/CSRF)** | **GO (STAGED FLAG ROLLOUT READY)** | Enable incrementally via `Authentication:CentralFederation:*` flags (`CENTRAL_AUTH_DEPLOYMENT_GUIDE.md §4`) once external IdPs register `https://api.scripe.org/api/v1/auth/oidc/callback` / `saml/acs/{id}`. |
| **Custom-Domain Session Micro-Relay (`/api/auth/session/*`) for Non-2FA Tenants** | **CONDITIONAL GO** | Ready for verified active custom domains (`SEC-RELAY-01`, `SEC-DOM-01`) **excluding** hybrid-2FA-enabled custom-domain SSO logins until follow-up `#1` below lands. Requires matching `>= 32`-char `SessionRelayHmacSecret` / `SCRIPE_SESSION_RELAY_HMAC_SECRET`. |
| **Custom-Domain Session Micro-Relay for Hybrid-2FA SSO Tenants** | **CONDITIONAL HOLD** | Pre-custom-domain+2FA follow-up (`#227`/`#228`): `CompleteOidcWorkspaceSelectionCommandHandler.Helpers.cs:48–86` and `useSsoCallbackHandler.ts:134–158` currently check cross-origin callback redirect prior to `requires2FA`, and `Verify2FACommand` (`AdminAuthController.TwoFactorAndSecurity.cs:73–93`) does not mint a post-2FA handoff ticket back to `ReturnOrigin`. Resolve before enabling custom-domain relay on hybrid-2FA tenants. |
| **Centralized Native Password / Passkey Migration (`EnableCentralNativeAndPasskeyMigration`)** | **NO-GO / LOCKED `false` BY DESIGN (`Decision 2`)** | Intentionally deferred. Additive `AdminPasskey.RpId` schema backfill (`'admin.scripe.org'`) and `AllowedRpIds = ["admin.scripe.org", "scripe.org"]` groundwork are deployed safely with zero breakage to existing passkeys. |
| **Oracle Database Hosting Promotion** | **CONDITIONAL HOLD** | `Oracle/20261123164600_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs:73` uses raw SQL function-based unique index DDL (`CASE WHEN "IS_DELETED" = 0 THEN "CREDENTIAL_ID" END`). Execute once against a live Oracle test container before Oracle production rollout. |
| **Real External Cloud IdP Browser Certification (`Decision 4`)** | **BLOCKED — External Configuration Required** | Protocol, SSRF, signature, JWKS, Entra `{tenantid}`, GitHub verified-email, SAML cert pinning, and SAML error localization are automated-verified; live third-party cloud sign-in requires external non-production IdP apps/certs outside git. |

---

## 3. Recommended Immediate Post-Merge Follow-Up Queue

1. **Custom-Domain + Hybrid-2FA Handoff Sequencing:** Update `CompleteOidcWorkspaceSelectionCommandHandler` + `useSsoCallbackHandler.ts` so `requires2FA` resolves centrally on `https://auth.scripe.org` *before* minting the final `ExternalAuthHandoffTicket` to `ReturnOrigin`, and allow `Verify2FACommand` / `VerifyUser2FACommand` to accept optional `ReturnOrigin`/`ReturnPath` and mint an `ExternalAuthHandoffTicket` back to verified custom domains.
2. **Oracle Migration Dry-Run:** Validate `20261123164600_AddPasskeyRpIdFilteredIndexAndEncryptedTotpStorage.cs` against a live Oracle container (`scripe db update -m Identity` on Oracle).
3. **Sandbox IdP Provisioning (Decision 4):** Provision non-production Google, Microsoft Entra ID, GitHub, and SAML test IdP credentials in an isolated secret store and run an unmocked external IdP browser certification pass.
