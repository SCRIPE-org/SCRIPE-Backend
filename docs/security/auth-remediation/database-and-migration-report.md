# SCRIPE Identity & Authentication — Database, Migration & Seeding Report

**Document ID:** Deliverable G (`database-and-migration-report.md`)  
**Branch:** `security/identity-auth-complete-hardening`  
**Verification Date:** 2026-11-23  
**Author Role:** Live QA, Database & Unmocked E2E Lead (`qa-team`)  
**Database Engine Verified Live:** PostgreSQL 18 (`SCRIPE_UAT`, port `5432`, credentials resolved out-of-band from local host configuration — zero secrets embedded)

---

## 1. Executive Summary

All multi-provider EF Core migrations (`PostgreSql`, `SqlServer`, `Oracle`), PostgreSQL schema tables, indexes, constraints, tenant security policies, RBAC permissions, edition entitlements/quotas, navigation menus, and double-execution development seeders were verified live against `SCRIPE_UAT`:

- **Multi-DB Migration Parity:** Verified matching `AddUnifiedAuthSecurityPoliciesAndResetGrants` migrations across `PostgreSql` (`20261123110610`), `SqlServer` (`20261123110601`), and `Oracle` (`20261123110605`).
- **Live Schema Status (`scripe db status --all`):** All `19` persistence schemas healthy — **`62` Applied • `0` Pending • `0` Unknown (`100%` Schema Parity)**, including Identity **`14/14` Applied**.
- **2× Idempotent Seeding (`Entitlements` + `Identity`):** Repeated executions completed with **0 errors, 0 warnings, and zero row-count drift** (`tenants=7`, `editions=5`, `features=176`, `edition_features=880`, `admins=391`, `users=1807`, `roles=386`, `permissions=456`).

---

## 2. Multi-Database Migration Parity

### 2.1 Security-Hardening Migration Set (`AddUnifiedAuthSecurityPoliciesAndResetGrants`)

| Provider | Migration Class / Timestamp ID | Path (`SCRIPE-Backend/src/Modules/Identity/Identity.Infrastructure/Migrations/...`) | Target Status |
|---|---|---|---|
| **PostgreSQL** | `20261123110610_AddUnifiedAuthSecurityPoliciesAndResetGrants` | `PostgreSql/20261123110610_AddUnifiedAuthSecurityPoliciesAndResetGrants.cs` | Applied live in `public."__EFMigrationsHistory"` (`EF Core 10.0.14`) |
| **SQL Server** | `20261123110601_AddUnifiedAuthSecurityPoliciesAndResetGrants` | `SqlServer/20261123110601_AddUnifiedAuthSecurityPoliciesAndResetGrants.cs` | Generated & tracked for multi-DB parity |
| **Oracle** | `20261123110605_AddUnifiedAuthSecurityPoliciesAndResetGrants` | `Oracle/20261123110605_AddUnifiedAuthSecurityPoliciesAndResetGrants.cs` | Generated & tracked for multi-DB parity |

Recent preceding Identity migrations verified on disk across all three providers (`PostgreSql` / `SqlServer` / `Oracle`):
- `AddAdminPostLoginLandingConfig` (`20261120211211` PG / `20261120210559` SQL / `20261120211154` ORA)
- `AddWorkspaceEntryStartPages` (`20261122130704` PG / `20261122130557` SQL / `20261122130639` ORA)
- `AddUnifiedAuthSecurityPoliciesAndResetGrants` (`20261123110610` PG / `20261123110601` SQL / `20261123110605` ORA)

### 2.2 Full Identity Migration Chain Verified in `SCRIPE_UAT`

Verified via `scripe db status -m Identity` (`14/14 Applied`):

1. `20261022190414_Initial`
2. `20261023233745_AddTenantDomain`
3. `20261105024335_AddIdempotencyReceipts`
4. `20261108125322_AddSovereignAccountWorld`
5. `20261113180527_AddUserBulkOnboardingParity`
6. `20261115020549_AddIdentityConcurrencyTokens`
7. `20261115215923_AddPasskeyAndWebAuthnSecurityFields`
8. `20261116111639_AddPersonalAccessTokenDescription`
9. `20261116113336_AddPersonalAccessTokenRowVersion`
10. `20261118222018_AddIdentityProviderTrustIdpMfa`
11. `20261120145944_AddTenantKind`
12. `20261120211211_AddAdminPostLoginLandingConfig`
13. `20261122130704_AddWorkspaceEntryStartPages`
14. `20261123110610_AddUnifiedAuthSecurityPoliciesAndResetGrants`

*(Note: EF Core tracks applied migration history in `public."__EFMigrationsHistory"` across all schemas; `scripe db status --all` confirms `62` applied across `19` persistence schemas with `0` pending and `0` unknown.)*

---

## 3. Live PostgreSQL Schema & Index Verification (`SCRIPE_UAT`)

### 3.1 Schema Changes Introduced by `AddUnifiedAuthSecurityPoliciesAndResetGrants`

Verified directly via `information_schema.columns` on `SCRIPE_UAT`:

#### `identity.tenant_settings` Security Columns Added
| Column Name | PostgreSQL Data Type | Nullable | Default | Purpose |
|---|---|---|---|---|
| `check_breached_passwords` | `boolean` | `NO` | `true` | Enables/disables offline denylist + contextual personal/tenant password checks |
| `password_history_count` | `integer` | `NO` | `5` | Number of historical hashes checked against reuse |
| `password_require_lowercase` | `boolean` | `NO` | `false` | Optional tenant-configured lowercase character enforcement |

Previously seeded/active sibling policy columns in `identity.tenant_settings` verified present: `password_min_length`, `password_require_uppercase`, `password_require_number`, `password_require_special`, `password_expiry_days`, `login_lockout_threshold`, `login_lockout_minutes`, `require2_f_a`, `identity_provider_mode`.

#### `identity.password_histories` Table (`AuditableEntity` + Principal Keying)
| Column | Data Type | Nullable | Notes |
|---|---|---|---|
| `id` | `uuid` | `NO` | PK (`PK_password_histories`) |
| `principal_type` | `integer` | `NO` | Distinguishes `Admin` vs `User` principal |
| `principal_id` | `uuid` | `NO` | Admin or User GUID |
| `password_hash` | `character varying` | `NO` | Historical `$s2$` credential hash (`SHA-256 Base64` pre-hash + `BCrypt` work factor `12`, plus legacy `$2a$/$2b$/$2y$` compatibility via `PasswordHasher.cs`) checked during reset / change-password |
| `recorded_at_utc` | `timestamp with time zone` | `NO` | Ordering timestamp for pruning to `password_history_count` |
| Audit/Soft-Delete Columns | `boolean` / `uuid` / `timestamptz` | Standard | `is_deleted`, `is_active`, `deleted_at`, `deleted_by`, `notes`, `created_at`, `created_by`, `modified_at`, `modified_by` |

#### `identity.password_reset_tokens` Table (`AuditableEntity` + Single-Use Hashed Grant)
| Column | Data Type | Nullable | Notes |
|---|---|---|---|
| `id` | `uuid` | `NO` | PK (`PK_password_reset_tokens`) |
| `normalized_email` | `character varying` | `NO` | Normalized recipient email |
| `token_hash` | `character varying` | `NO` | SHA-256 hash only (raw grant/magic token never persisted) |
| `purpose` | `character varying` | `NO` | e.g. `password_reset` / `reset_grant` |
| `scoped_tenant_id` | `uuid` | `YES` | Optional tenant lock for scoped resets |
| `allowed_tenant_ids_json` | `character varying` | `NO` | Serialized multi-workspace allowlist |
| `source_credential_id` | `uuid` | `YES` | Originating `otp_codes.id` or credential source |
| `expires_at` | `timestamp with time zone` | `NO` | UTC expiration bound |
| `failed_attempts` | `integer` | `NO` | Tracks failed grant consumption attempts |
| `is_consumed` | `boolean` | `NO` | Remains `false` on HTTP `422` validation failure; flipped atomically to `true` on `204` reset |
| `consumed_at` | `timestamp with time zone` | `YES` | UTC timestamp of atomic consumption |
| Audit/Soft-Delete Columns | `boolean` / `uuid` / `timestamptz` | Standard | Full `AuditableEntity` metadata |

### 3.2 Live Index Verification (`pg_indexes`, Schema `identity`)

Inspected directly in `pg_indexes` (`36` indexes across the 7 core authentication/security tables; key hardened tables shown below):

| Table | Index Name | Definition Summary |
|---|---|---|
| `password_histories` | `PK_password_histories` | `UNIQUE btree (id)` |
| `password_histories` | `IX_PwdHist_Principal_RecAt` | `btree (principal_type, principal_id, recorded_at_utc)` |
| `password_reset_tokens` | `PK_password_reset_tokens` | `UNIQUE btree (id)` |
| `password_reset_tokens` | `IX_PwdResetTok_Hash` | `UNIQUE btree (token_hash)` |
| `password_reset_tokens` | `IX_PwdResetTok_Email_State` | `btree (normalized_email, purpose, is_consumed, expires_at)` |
| `password_reset_tokens` | `IX_PwdResetTok_Expires` | `btree (expires_at)` |
| `otp_codes` | `PK_otp_codes` | `UNIQUE btree (id)` |
| `otp_codes` | `IX_otp_codes_email_purpose_expires_at` | `btree (email, purpose, expires_at)` |
| `otp_codes` | `IX_otp_codes_admin_id`, `IX_otp_codes_user_id`, `IX_otp_codes_expires_at` | Lookup & cleanup indexes |
| `refresh_tokens` | `PK_refresh_tokens`, `IX_refresh_tokens_token` | `UNIQUE btree (id)`, `UNIQUE btree (token)` |
| `refresh_tokens` | `IX_refresh_tokens_admin_id`, `IX_refresh_tokens_user_id`, `IX_refresh_tokens_expires_at` | Session revocation & expiry sweep |
| `tenant_settings` | `PK_tenant_settings`, `IX_tenant_settings_tenant_id` | Per-tenant policy lookup |
| `admins` | `PK_admins`, `IX_admins_email`, `IX_admins_username`, `IX_admins_tenant_id_email`, `IX_admins_password_reset_token_hash`, `IX_admins_magic_link_token_hash`, `IX_admins_account_setup_token_hash`, etc. | Token hash & credential lookups |

---

## 4. Idempotent Seeding & Runtime UAT Readiness Verification

### 4.1 Double-Execution Seeding Commands (`2× Idempotency Proof`)

| Step | Command | Result | Duration | Errors / Warnings |
|---|---|---|---|---|
| 1 | `scripe db seed --dev -m Entitlements` (Run 1) | Completed | `26.54 s` | `0` errors / `0` warnings |
| 2 | `scripe db seed --dev -m Entitlements` (Run 2) | Idempotent no-duplicate | `28.25 s` | `0` errors / `0` warnings |
| 3 | `scripe db seed --dev -m Identity` (Run 1) | Completed | `24.59 s` | `0` errors / `0` warnings |
| 4 | `scripe db seed --dev -m Identity` (Run 2) | Idempotent no-duplicate | `23.61 s` | `0` errors / `0` warnings |

### 4.2 Row-Count Stability Across 2× Seeding Runs

Baseline database row counts verified identical before and after running `Entitlements` + `Identity` dev seeders twice (`0` duplicate rows inserted):

| Schema | Table | Live Row Count (`SCRIPE_UAT`) |
|---|---|---|
| `identity` | `tenants` | `7` |
| `identity` | `tenant_settings` | `7` |
| `identity` | `tenant_domains` | `7` |
| `identity` | `workspaces` | `8` |
| `identity` | `admins` | `391` |
| `identity` | `admin_roles` | `391` |
| `identity` | `users` | `1807` |
| `identity` | `roles` | `386` |
| `identity` | `permissions` | `456` |
| `identity` | `role_permissions` | `8543` |
| `identity` | `tenant_permissions` | `3119` |
| `identity` | `menu_items` | `116` |
| `identity` | `identity_providers` | `5` |
| `entitlements` | `editions` | `5` |
| `entitlements` | `features` | `176` |
| `entitlements` | `edition_features` | `880` |

### 4.3 Effective Tenant Security Policies & Entitlement Quotas in `SCRIPE_UAT`

Verified live across all 7 seeded tenants + active subscriptions (`entitlements.edition_features` + `identity.tenant_settings`):

| Tenant Code | Active Edition | `tenant_settings.password_min_length` | Edition `Identity.PasswordPolicy.MinLength` | `RequireSpecial` | `HistoryCount` | `CheckBreached` | `LockoutThreshold / Minutes` | `Identity.Require2FA` (Edition Feature) |
|---|---|---|---|---|---|---|---|---|
| `SCRIPE` | `scripe-internal` | `12` | `12` | `true` | `5` | `true` | `3 / 15` | `false` |
| `AHLY` | `sports-enterprise` | `8` *(elevated to `12` by edition)* | `12` | `false` | `5` | `true` | `5 / 15` *(Edition maxAttempts: `3`)* | `true` |
| `ACFC` | `sports-enterprise` | `8` *(elevated to `12` by edition)* | `12` | `false` | `5` | `true` | `5 / 15` | `true` |
| `FALCON` | `sports-ultra` | `8` *(elevated to `12` by edition)* | `12` | `false` | `5` | `true` | `5 / 15` | `true` |
| `CITY` | `sports-pro` | `8` | `8` | `false` | `5` | `true` | `5 / 15` | `false` |
| `APEX` | `sports-pro` | `8` | `8` | `false` | `5` | `true` | `5 / 15` | `false` |
| `COMMUNITY` | `sports-starter` | `8` | `0` | `false` | `5` | `true` | `5 / 15` | `false` |

### 4.4 Permissions, Features & Navigation Readiness

- **Permissions:** `456` total permissions seeded in `identity.permissions` (`56` Identity/Admin/Role/Tenant/User permissions), wired into `role_permissions` (`8543`) and `tenant_permissions` (`3119`).
- **Features & Quotas:** `176` feature/quota definitions across `5` editions (`880` `edition_features` rows), including `Identity.2FA.Enabled`, `Identity.Require2FA`, `Identity.PasswordPolicy.MinLength`, `Identity.Login.MaxAttempts`, `Identity.Session.MaxConcurrent`, `Identity.Session.TimeoutMinutes`, `Identity.Admins.ResetPassword.Enabled`, `Identity.SecurityPage.Enabled`, `Identity.IdentityProviders.Enabled`.
- **Navigation Menus:** `116` menu items in `identity.menu_items`, including bilingual `/admins` (`Admins` / `المشرفون`) plus self-service security routes (`/account/security`, `/login`, `/forgot-password`, `/reset-password`).

---

## 5. Related Architecture Documentation & Interactive Archify Boards

- Threat Model (Deliverable D): [auth-security-threat-model.md](./auth-security-threat-model.md)
- Remediation Register (Deliverable A): [remediation-register.md](./remediation-register.md)
- Verification & E2E Report (Deliverable E): [test-and-verification-report.md](./test-and-verification-report.md)
- Interactive Docs Portal (`/archify`): `identity-auth-security-erd.html`, `identity-auth-recovery-hardening-fullstack.html` in `SCRIPE-Docs-Portal/public/archify-hub/`
