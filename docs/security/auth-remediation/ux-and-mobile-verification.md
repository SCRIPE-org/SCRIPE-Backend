# SCRIPE Identity & Authentication — UI/UX, Accessibility, Bilingual RTL & Mobile Verification Report

**Document ID:** Deliverable F (`ux-and-mobile-verification.md`)  
**Branch:** `security/identity-auth-complete-hardening`  
**Verification Date:** `2026-11-23`  
**Author Role:** UI/UX, Accessibility & Mobile Expert (`ui-ux-expert`)  
**Verified Baseline:**  
- **Live Backend:** `http://localhost:5035` (`SCRIPE-Backend` `366549467`, PostgreSQL 18 `SCRIPE_UAT`)  
- **Live Frontend:** `http://localhost:3000` (`SCRIPE-Frontend` `35822b3bb` UI + `4a81c5a7f` unmocked E2E)  
- **Sibling Monorepo Commits:** `SCRIPE-Coach-App` `a51a129`, `SCRIPE-Dev-Tools` `e838fe5`, `SCRIPE-Docs-Portal` `b546511`  
- **Security Policy Compliance:** Zero plaintext passwords, PostgreSQL credentials, HMAC keys, `VerifierKey`, or JWT tokens embedded.

---

## 1. Executive Summary

Every authentication, recovery, security-vault, mandatory-MFA wall, and administrator password-dialog UI surface across `SCRIPE-Frontend` passed final visual screenshot inspection (`12/12` full-resolution PNGs captured during unmocked Playwright E2E and archived out-of-repo in the session Brain `screenshots/` bundle per binary-free git policy), live Chromium DOM/CSS/keyboard/overflow probing (`10/10` viewport/locale/theme combinations on `/login`, `/forgot-password`, and `/reset-password`), localized EN/AR parity validation (`112` module locale pairs, `19,734` keys, `0` missing keys), architectural boundary checks (`overallScore: 92`, `0` criticals), and targeted Vitest UI/accessibility runs (`69/69` files / `507/507` tests on `src/modules/shared/auth` + `src/core/ui`; `18/18` files / `112/112` tests on `src/modules/shared/profile` and related accessibility/reset suites).

All concrete pre-certification UI/UX, responsive layout, bidirectional rendering, and server-UI contract issues identified during live inspection and pre-lock screenshot review were resolved in commits `8d71af284`, `0ad189637`, `413b2cd2c`, `37ebdcce9`, `35822b3bb` (`SCRIPE-Frontend`) and `366549467` (`SCRIPE-Backend`) prior to final `5/5` Chromium E2E capture (`4a81c5a7f`).

---

## 2. Evaluation Criteria & Overall Verdict

| Criterion | Outcome | Summary of Evidence |
|---|---|---|
| **1. `@core/ui/*` Primitive Parity, `--nx-*` / Vault Tokens & Visual Hierarchy** | **PASS** | Zero raw HTML `<input>`, `<button>`, `<select>`, `<textarea>`, or `<dialog>` elements across `signin`, `password-reset`, `profile/core` security views, and `AdminRoleDialogs`. Shared `<PasswordWithPolicyField>` + `<PasswordPolicyChecklist>` renders policy-driven rules cleanly across reset, Account Security, and `/admins` dialogs. |
| **2. Bilingual EN LTR & AR RTL (`dir="rtl"`) Parity** | **PASS** | `scripe validate-locales` verified `0` missing EN/AR keys and `0` undefined keys across `19,734` keys. Full `dir="rtl"` mirroring verified live in screenshots `02`, `05`, and `11` (`ArrowLeft rtl:rotate-180`, `<bdi dir="ltr">` atomic email embedding, zero clipped Arabic strings or raw keys). |
| **3. Light & Dark Contrast, Focus Rings, Keyboard & ARIA Accessibility** | **PASS** | Signal Lime primary CTA (`--nx-accent-fill: #c6ff00` / `--nx-on-fill: #0b0d10`), Light-mode `--sx-field-*` visible borders (`rgba(76, 98, 0, 0.12)`), Dark/Light `--nx-focus` and vault focus rings, semantic `<Alert variant="warning">` amber banner (`10`, `11`), and proper `<h1>` + `<main>` landmark hierarchy verified across all surfaces. |
| **4. Mobile (`390x844`) Responsiveness & Overflow Discipline** | **PASS** | Exact `390px` horizontal document fit (`0px` overflow) across `/login`, `/forgot-password`, `/reset-password` (including 6-slot OTP entry `05` and magic-link new password `07`), and full vertical `/account/security?mfa_enroll=true` AR/RTL mobile scroll (`11`). |
| **5. Secret-Free Documentation Compliance** | **PASS** | Zero passwords, database credentials, HMAC secrets, or raw bearer tokens included anywhere in this document. |

---

## 3. Defect-to-Fix Closure Ledger (Pre-Lock Findings -> Final Verification)

During live UI inspection and pre-final screenshot verification, the swarm surfaced and resolved eight concrete UI/UX and client-contract defects before locking the final `01`–`12` screenshots:

| ID / Source | Defect Observed Pre-Lock | Root Cause & Affected Files | Fix Commit | Post-Fix Verification Evidence |
|---|---|---|---|---|
| **UX-01** (`#122`) | 6-slot `OtpInputField` risked overflowing `390px` mobile cards at fixed `46px` width + `gap-2`. | Fixed slot sizing in `src/core/ui/otp-input-field.tsx`. | `8d71af284` | Updated to responsive `h-12 w-9 sm:h-[56px] sm:w-[46px]` with `gap-1 sm:gap-2`; verified in `05` (`390x844`, `0px` overflow). |
| **UX-02** (`#122`) | Mandatory MFA banner used custom div styling instead of standard semantic alert tokens. | Custom inline alert container in `AccountSecurityView.tsx`. | `8d71af284` | Migrated `mfa-enrollment-required-banner` to `@core/ui/alert` `Alert variant="warning"` (`border-warning-strong/40 bg-warning/15`); verified in `10` & `11`. |
| **UX-03** (`#122`) | Light-mode `MagicLinkRequestForm` input border lacked `--sx-field-*` surface tokens; `invalid-link`, `SuccessStep`, and `DesktopHeading` lacked `<h1>`; `MagicLinkSentScreen` missed RTL icon flip. | Missing `--sx-field-*` vars, `<h2>` instead of `<h1>`, static arrow in `MagicLinkSentScreen.tsx`. | `8d71af284` | Live sub-step Chromium check measured `#magic-link-email` `borderColor: rgba(76, 98, 0, 0.12)` & `backgroundColor: rgba(76, 98, 0, 0.04)`, `hasH1: true`, and `ArrowLeft` `rtl:rotate-180`. |
| **UX-04** (`#125`/`#126`) | Login lockout banner displayed literal placeholder `{minutes}`; `AdminRoleDialogs` displayed literal `"Reset Password Description"` subtitle; `NewPasswordStep` Confirm Password used dim uppercase label; RTL broke email across lines & disabled resend pill looked cramped. | BE literal `auth.accountLocked` template string; unresolved `admin.en.ts:114` copy; missing `<bdi dir="ltr">` in `OtpStep`/`MethodStep`; label styling mismatch in `NewPasswordStep.tsx`. | `366549467` (BE), `0ad189637` (FE) | Screenshot `03` shows `"Please try again after 15 minutes"`; `12` shows `"Reset password for Platform Operations"`; `06` shows uniform `"New Password"` / `"Confirm Password"` labels (`text-xs font-semibold text-nx-ink`); `05` keeps `city.admin@scripe-dev.local` atomic via `<bdi dir="ltr">`. |
| **UX-05** (`#142`) | Hidden `<input>` inside `input-otp` (`calc(100% + 40px)`) pushed element `scrollWidth` wider than mobile viewport on OTP entry. | Unclipped `input-otp` wrapper in `src/core/ui/input-otp.tsx` & `otp-input-field.tsx`. | `413b2cd2c` | Added `max-w-full overflow-hidden` on `InputOTP` wrapper and `w-full max-w-full overflow-hidden p-1` on `OtpInputField`; verified `0px` horizontal overflow in `05` (`390x844`). |
| **UX-06** (`#149`) | `#token=` magic-link password recovery stalled on `/reset-password` in React 19 StrictMode dev double-mount before reaching `WorkspacesStep`/`NewPasswordStep`. | Initial verification hook guard triggered cleanup on first StrictMode unmount in `useRecoveryInitialLink.ts` & `useMagicLinkCallbackViewModel.ts`. | `37ebdcce9` | Added `isMountedRef` StrictMode-safe resolution; verified live on mobile `#token=` arrival in screenshot `07` (`390x925`, `New Password` step rendered + fragment scrubbed). |
| **UX-07** (`#155`) | Authenticated `/account/security` Change Password called `/api/v1/admins/undefined/change-password` (`404 Invalid Admin ID`). | `ProfileService.ts` read `me.id` whereas `GET /api/v1/account/dossier` returns `adminId`. | `35822b3bb` | Resolved `(me?.adminId ?? me?.id ?? "").trim()` with fail-closed error guard; verified live HTTP `200` + green `password-change-success` alert in screenshot `09`. |
| **UX-08** (`#155`/`#156`) | `AccountSecurityView.tsx:218` displayed static hardcoded `"12 characters"` copy directly above dynamic `8`-character Pro `PasswordPolicyChecklist`. | `profile.security.passwordRequirements` in `profile.en.ts:58` & `profile.ar.ts:58`. | `35822b3bb` | Replaced EN/AR copy with policy-agnostic guidance (*"Your new password must meet your organization's active password policy."* / *"يجب أن تستوفي كلمة المرور الجديدة سياسة كلمات المرور الفعّالة لمؤسستك."*), verified in `09` (EN) & `11` (AR). |

---

## 4. `@core/ui/*` Primitive Parity & Nexus Token Compliance

Code-level and computed-style verification confirms strict reuse of SCRIPE shared UI primitives (`@core/ui/*`) and Nexus / Vault design tokens (`--nx-*`, `--sx-*`) across every audited module:

| Surface / Module | Key Components & Views Audited | Primitive Compliance | Token & Visual Contract |
|---|---|---|---|
| **Login & Alternate Methods** (`/login`) | `LoginView`, `LoginLayoutRouter`, `SplitRightLayout`, `CredentialsForm`, `MagicLinkRequestForm`, `MagicLinkSentScreen`, `PhoneOtpForm`, `TwoFactorForm`, `PostCredentialWorkspaceSelector` | `Button`, `Input`, `PasswordInput`, `OtpInputField` (`variant="vault"`), `PhoneInput`, `Alert` | Uses `--sx-*` dark/light vault tokens paired with `--nx-accent-fill` / `--nx-on-fill` and accessible focus outlines. Light-mode `MagicLinkRequestForm` & `PhoneOtpForm` measured crisp `rgba(76, 98, 0, 0.12)` borders and `rgba(76, 98, 0, 0.04)` fills. |
| **Unified Password Recovery** (`/forgot-password`, `/reset-password`) | `PasswordRecoveryView`, `RequestStep`, `MethodStep`, `OtpStep`, `WorkspacesStep`, `WorkspaceCheckCard`, `NewPasswordStep`, `SuccessStep`, `StepDots` | `Button`, `Input`, `OtpInputField`, `PasswordWithPolicyField`, `PasswordPolicyChecklist`, `Alert`, `Progress`, `Label` | Unified ViewModel & components eliminate duplicated reset forms. `PasswordPolicyChecklist` dynamically renders backend `PasswordPolicyDto` rules (`minLength`, `requireUppercase`, `requireLowercase`, `requireNumber`, `requireSpecial`, `historyCount`, `checkBreachedPasswords`) with Fail-Closed loading/retry support. |
| **Account Security Vault & Forced Change** (`/account/security`, `/change-password`) | `AccountSecurityView`, `ForceChangePasswordView`, `ForceChangePasswordCardSection`, `PasswordChangeForm`, `TwoFactorStatus`, `TwoFactorWizardModal`, `EnrollPasskeyModal`, `SudoVerificationModal` | `NexusLayout`, `ProfileRailLayout`, `Alert` (`variant="warning"` & success feedback), `PasswordWithPolicyField`, `PasswordPolicyChecklist`, `OtpInputField`, `Button`, `Card` | Enforces `--nx-*` surface hierarchy (`--nx-ground`, `--nx-raised`, `--nx-line`, `--nx-ink`, `--nx-accent-fill`). `mfa_enroll=true` route wall renders semantic amber `Alert variant="warning"` and suppresses unrelated workspace navigation while keeping `Account Security` active. |
| **Administrator Password Dialogs** (`/admins`) | `AdminsView`, `AdminRoleDialogs` (`ResetPasswordDialog`, `ManualSetupDialog`), `GenericForm` (Create Admin) | `Dialog`, `PasswordWithPolicyField`, `PasswordPolicyChecklist`, `Button`, `Label` | `ResetPasswordDialog` and `ManualSetupDialog` fetch live `GET /api/v1/auth/admin/password-policy`, gate submit on `isPasswordPolicyMet(...)`, and embed `Reset password for <Name>` with zero raw HTML inputs or dialogs. |

---

## 5. Bilingual EN LTR & AR RTL Parity

1. **Automated Dictionary Parity (`scripe validate-locales` on `4a81c5a7f`):**
   - `112` module locale pairs scanned; `19,734` keys in global registry.
   - **EN/AR Parity:** `0` missing keys.
   - **Usage Integrity:** `0` undefined keys referenced in code.
2. **Visual & Directional Mirroring Verified in Live Chromium & PNGs:**
   - **Split-panel directional flip (`01` EN Dark vs `02` AR Light):** In `dir="rtl"`, the vault sign-in card mirrors cleanly to the left column while the hero typography and SCRIPE mark mirror to the right column (`scrollWidth: 1440px`, `0px` overflow).
   - **Logical icon & arrow orientation:** `PasswordInput` eye reveal icons mirror cleanly (`pe-10`), `Back to login` / `رجوع` arrows flip (`rtl:rotate-180` in `MagicLinkSentScreen` and mirrored `→ رجوع` in `05`), and login CTA arrows mirror (`Sign In ->` vs `دخول ←`).
   - **Bidi isolation for emails (`<bdi dir="ltr">`):** In `05` (`390x844` AR RTL), `city.admin@scripe-dev.local` renders as a single unbroken left-to-right token nested smoothly beneath RTL Arabic copy `"أرسلنا رمزاً مكوناً من 6 أرقام إلى"`.
   - **Alert & Sidebar RTL layout (`11`):** Arabic `mfa-enrollment-required-banner` places the warning icon on the right logical start edge (`start-4`) with RTL-aligned heading/body copy (`ps-7`), SSO badges (`عام للمنصة`, `متاح`, `خاص بالمؤسسة`), and stacked sidebar navigation cards without horizontal clipping across the full `4111px` mobile scroll.
   - **Dynamic policy subtitle parity (`09` & `11`):** Both EN (`"Your new password must meet your organization's active password policy."`) and AR (`"يجب أن تستوفي كلمة المرور الجديدة سياسة كلمات المرور الفعّالة لمؤسستك."`) wrap cleanly with zero hardcoded character counts.

---

## 6. Light/Dark Contrast, Focus Rings & Accessibility Audit

Live read-only Chromium Playwright DOM/CSS probing on `http://localhost:3000` (`4a81c5a7f`) plus focused Vitest accessibility tests confirmed:

| Route | Lang / Theme / Viewport | `dir` | `scrollWidth / vw` (`overflowX`) | `headerOverlap` | `unlabeledButtons` | `rawKeyMatches` | `hasH1` / `hasMain` | Observed Focus / Header Spacing Metrics | Console Errors |
|---|---|---|---|---|---|---|---|---|---|
| `/login` | EN Light `1440x900` | `ltr` | `1440 / 1440` (`0px`) | `false` | `0` | `[]` | `true` / `true` | `BUTTON` focus `rgb(74, 97, 0) solid 3px` | `0` |
| `/login` | EN Dark `1440x900` | `ltr` | `1440 / 1440` (`0px`) | `false` | `0` | `[]` | `true` / `true` | `BUTTON` focus `rgb(200, 255, 0) solid 3px` | `0` |
| `/login` | AR Light `1440x900` | `rtl` | `1440 / 1440` (`0px`) | `false` | `0` | `[]` | `true` / `true` | `BUTTON` focus `rgb(74, 97, 0) solid 3px` | `0` |
| `/login` | AR Dark `390x844` | `rtl` | `390 / 390` (`0px`) | `false` | `0` | `[]` | `true` / `true` | `BUTTON` focus `rgb(200, 255, 0) solid 3px` | `0` |
| `/login` | EN Light `390x844` | `ltr` | `390 / 390` (`0px`) | `false` | `0` | `[]` | `true` / `true` | `BUTTON` focus `rgb(74, 97, 0) solid 3px` | `0` |
| `/forgot-password` | EN Light `1440x900` | `ltr` | `1440 / 1440` (`0px`) | `false` | `0` | `[]` | `true` / `true` | Header controls cleanly separated (`24..116` vs `1290..1416`) | `0` |
| `/forgot-password` | AR Dark `390x844` | `rtl` | `390 / 390` (`0px`) | `false` | `0` | `[]` | `true` / `true` | Header controls cleanly separated (`24..116` vs `262..366`) | `0` |
| `/forgot-password` | EN Dark `390x844` | `ltr` | `390 / 390` (`0px`) | `false` | `0` | `[]` | `true` / `true` | Header controls cleanly separated (`24..116` vs `262..366`) | `0` |
| `/reset-password` | EN Light `1440x900` | `ltr` | `1440 / 1440` (`0px`) | `false` | `0` | `[]` | `true` / `true` | Radix focusable trigger (`1440` width, `24..116` vs `1290..1416`) | `0` |
| `/reset-password` | AR Dark `390x844` | `rtl` | `390 / 390` (`0px`) | `false` | `0` | `[]` | `true` / `true` | Radix focusable trigger (`390` width, `24..116` vs `262..366`) | `0` |

Additional contrast and ARIA invariants visually confirmed in `01`–`12`:
- **Primary Signal Lime CTA Contrast:** `--nx-accent-fill: #c6ff00` paired with `--nx-on-fill: #0b0d10` renders high-contrast dark ink on active CTAs (`03`, `06`, `09`, `10`, `11`).
- **Focus Indicator Visibility:** Focused inputs clearly show lime/accent focus outlines across dark vault inputs (`01`, `07`, `08`) and dark admin dialogs (`12`).
- **Live Validation & Error Regions:** Server validation errors (`03`, `06`), client match confirmation (`"Passwords match."` in `06`), and live password requirement rows (`data-met="true|false"` checkmarks + icons + strength `Progress` bar in `06`, `07`, `12`) never rely on color alone.

---

## 7. Inspected Screenshot Evidence Catalog (`01`–`12`)

Every screenshot below was generated by the unmocked Chromium Playwright certification run (`SCRIPE-Frontend/e2e/auth-security-and-recovery.spec.ts` on `366549467` + `35822b3bb` / `4a81c5a7f`), inspected pixel-by-pixel via `read_file` with exact PNG IHDR resolution measured prior to moving binaries into the session Brain `screenshots/` archive:

| # | Screenshot File | Dimensions (Size) | Route / State | Locale / Theme / Viewport | Inspected Visual Observations |
|---|---|---|---|---|---|
| **01** | `01-login-en-dark-desktop.png` | `1440x900` (`554.6 KB`) | `/login` initial state | EN LTR • Dark • Desktop | Split-right dark vault card, crisp lime focus ring on email field, masked password with eye toggle, 2×2 method chips (`Magic link`, `Passkey`, `Phone`, `QR Code`), `Google` & `Microsoft` SSO buttons, clean footer landmarks. |
| **02** | `02-login-ar-rtl-light-desktop.png` | `1440x900` (`504.0 KB`) | `/login` mirrored state | AR RTL • Light • Desktop | Full RTL layout reversal (card left, Arabic headline right), distinct light-mode input surfaces & borders, eye icon on left edge of password field, `دخول ←` directional arrow, zero clipped Arabic copy. |
| **03** | `03-login-lockout-error-en-desktop.png` | `1440x929` (`515.1 KB`) | `/login` account lockout | EN LTR • Dark • Desktop | Red error alert displays numeric countdown: `"Account is locked due to multiple failed login attempts. Please try again after 15 minutes"` (closing `{minutes}` template defect). Signal Lime `Sign In ->` CTA sharp contrast. |
| **04** | `04-forgot-password-method-en-desktop.png` | `1440x900` (`471.5 KB`) | `/forgot-password` Step `2/5` | EN LTR • Dark • Desktop | `How should we reach you?` `<h1>`, target email displayed beneath, step indicator (`2/5`), `Verification code` & focused/highlighted `Magic link` method cards with chevrons. |
| **05** | `05-forgot-password-otp-ar-rtl-mobile.png` | `390x844` (`135.8 KB`) | `/forgot-password` Step `3/5` OTP | AR RTL • Dark • Mobile | Top bar non-overlapping (`SCRIPE` right, flags/theme left), `→ رجوع` & `3/5`, unbroken LTR `city.admin@scripe-dev.local` below Arabic instructions, all 6 `OtpInputField` slots (`[ ][ ][ ] - [ ][ ][ ]`) cleanly inside `390px` card (`0px` overflow), comfortably padded `إعادة الإرسال خلال 59ث` cooldown control (see §9 note). |
| **06** | `06-reset-password-policy-422-en-desktop.png` | `1440x1127` (`574.5 KB`) | `/reset-password` Step `5/5` (`422` preservation) | EN LTR • Dark • Desktop | Workspace subtitle (`For City Football Performance Club`), dynamic `PasswordPolicyChecklist` (`Strength: Strong`, 8-char / uppercase / number / 5-history / breached screening), matching `New Password` & `Confirm Password` label hierarchy (`"Passwords match."`), destructive `422` alert (`"This password is too common. Please choose a stronger password"`), inputs preserved for immediate retry. |
| **07** | `07-reset-password-magic-link-mobile.png` | `390x925` (`155.4 KB`) | `/reset-password` via `#token=` | EN LTR • Dark • Mobile | StrictMode-safe initial `#token=` resolution directly opens `For Community Youth Sports Hub` new-password form after scrubbing URL hash (`replaceState`); focused input ring + full readable checklist fit `390px` width cleanly. |
| **08** | `08-login-reset-success-banner-en-desktop.png` | `1440x926` (`518.2 KB`) | `/login?reset=success` | EN LTR • Dark • Desktop | Emerald success banner (`"Password updated"` / `"Sign in with your new password to continue."`) inside dark vault card with focused pre-populated email field and zero auto-login. |
| **09** | `09-account-security-change-password-en-desktop.png` | `1440x2325` (`342.4 KB`) | `/account/security` Change Password | EN LTR • Dark • Desktop | Top bar cleanly pinned (`window.scrollTo(0, 0)`), workspace card (`City Football Performance Club • sports-pro`), sidebar identity dossier (`Oliver Sterling @cityadmin`), policy-agnostic subtitle (`"Your new password must meet your organization's active password policy."`), and green confirmation banner (`"Password updated! Your current session remains active and all other sessions were signed out."`) without dropping the active session. |
| **10** | `10-account-security-mfa-enroll-wall-en-desktop.png` | `1440x2446` (`367.7 KB`) | `/account/security?mfa_enroll=true` | EN LTR • Dark • Desktop | Enforced MFA account (`Platform Sovereign Scope`) displaying semantic amber `<Alert variant="warning">` (`"Two-Factor Authentication Required"`), active Vault controls (`+ Add Passkey`, `3` SSO providers, `Two-Factor Authentication -> Enable`, `Change Password`), and zero navigation bypass. |
| **11** | `11-account-security-mfa-enroll-ar-rtl-mobile.png` | `390x4111` (`240.8 KB`) | `/account/security?mfa_enroll=true` | AR RTL • Light • Mobile | Entire multi-section Security Vault stacked smoothly into `390px` RTL Light column: header controls fit cleanly, warning alert icon right-aligned with Arabic text (`"المصادقة الثنائية مطلوبة"`), Arabic policy-agnostic password subtitle (`"يجب أن تستوفي كلمة المرور الجديدة سياسة كلمات المرور الفعّالة لمؤسستك."`), full light-mode card borders, `0px` horizontal overflow. |
| **12** | `12-admins-reset-password-policy-dialog-en-desktop.png` | `1440x900` (`109.6 KB`) | `/admins` `ResetPasswordDialog` | EN LTR • Dark • Desktop | Filtered `opsadmin` row behind modal backdrop; clean subtitle `"Reset password for Platform Operations"`; focused `Write Password *` input showing live `minLength: 8` server policy (`Strength: Fair` with `At least 8 characters` unchecked on a 3-char probe while uppercase & number check green), keeping `Reset Password` disabled until policy met. |

---

## 8. Supporting Automated Verification Runs (Final Commit State)

Executed directly against `SCRIPE-Frontend` `4a81c5a7f` / `35822b3bb` and `http://localhost:3000`:

| Check | Scope / Command | Outcome | Observed Result |
|---|---|---|---|
| **Live Public DOM / CSS / A11y Audit** | Read-only Chromium audit (`10` combinations across `/login`, `/forgot-password`, `/reset-password` on `:3000`) | **PASS** | `10/10` passed: `0px` overflow, `0` console errors, `0` raw locale keys, `0` unlabeled buttons, `hasH1: true`, `hasMain: true`, `headerOverlap: false`. |
| **Live Login Sub-Step Mobile Check** | Read-only Chromium audit (`MagicLinkRequestForm`, `PhoneOtpForm`, `390x844` Light on `:3000`) | **PASS** | `#magic-link-email` & `#phone-number` both measured `borderColor: rgba(76, 98, 0, 0.12)`, `backgroundColor: rgba(76, 98, 0, 0.04)`, `docOverflow: 0`. |
| **Locale Deep Audit** | `scripe validate-locales` | **PASS** | `112` pairs, `19,734` keys, `0` missing EN/AR keys, `0` undefined keys (`1.28s`). |
| **Frontend Architecture Gate** | `scripe arch-check --target frontend --json` | **PASS (`0` Critical)** | `overallScore: 92` (`critical: 0`); `shared/auth: 90` (`account-setup: 100`, `core: 100`, `password-reset: 95`, `signin: 98`, `signup: 98`); `shared/profile: 94`; `admin/identity: 74` (`admin: 97`). |
| **Profile, Reset & A11y Vitest Suite** | `vitest run ... ProfileAccessibilityAndPrefs src/modules/shared/profile` | **PASS** | **`18/18` files, `112/112` tests passed** (`15.90s`). |
| **Auth & Core UI Vitest Suite** | `vitest run src/modules/shared/auth src/core/ui` | **PASS** | **`69/69` files, `507/507` tests passed** (`73.85s`). |

---

## 9. Non-Blocking Post-Certification Polish Notes

No blocking UX, accessibility, localization, contrast, or responsiveness defects remain. Two subtle visual details observed in the captured screenshots are documented transparently as optional low-priority follow-ups:

1. **Disabled OTP Resend Hairline Outline (`05-forgot-password-otp-ar-rtl-mobile.png`):** Despite `variant="ghost"` and `disabled:!border-transparent` in `OtpStep.tsx:102`, the disabled cooldown button still renders a subtle pill border around cleanly padded `إعادة الإرسال خلال 59ث` text (`px` padding and readability are intact with `0px` overflow). Inspecting CSS cascade interaction with `@core/ui/button` base `border` classes can make the cooldown purely text-only if desired.
2. **Initial Sidebar Dossier Skeleton on Immediate MFA Redirect (`10` & `11`):** Because Playwright captured the `mfa-enrollment-required-banner` immediately upon redirect to `/account/security?mfa_enroll=true`, `ProfileRailSidebarCard` shows subtle loading bars in `10` & `11` while the profile dossier query finishes hydrating (whereas `Platform Sovereign Scope` and the `AE` avatar monogram are already populated in the top bar).
