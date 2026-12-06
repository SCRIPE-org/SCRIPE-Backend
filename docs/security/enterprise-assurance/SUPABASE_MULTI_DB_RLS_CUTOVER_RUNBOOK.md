# SCRIPE Zero-Downtime Supabase Multi-DB RLS & Railway Cutover Runbook

**Target Database:** Supabase `SCRIPE-Platform` (Project Ref: `rtpucujpmkkxbchwuokp`, PostgreSQL `17.11`)  
**Target Runtime:** Railway Backend (`api.scripe.org`, rootless `.NET 10` container `:8080`, `x-railway-edge: cdg1`)  
**Scope:** Provisioning least-privilege runtime role `scripe_app` (`NOSUPERUSER NOBYPASSRLS`), dual connection string separation (`:6543` Supavisor Transaction Mode vs `:5432` Direct/Session Mode), `public."__EFMigrationsHistory"` lockdown, `identity.tr_guardian_*_fn` `search_path` hardening, `core.rls_*()` planner-inlineable helper functions, phased zero-downtime cutover, post-cutover verification, and instant rollback without dropping policies.  
**Related Docs:** [`SECURITY_DEPLOYMENT_VERIFICATION.md`](./SECURITY_DEPLOYMENT_VERIFICATION.md) · [`DOMAIN_AND_TENANT_SECURITY_MATRIX.md`](./DOMAIN_AND_TENANT_SECURITY_MATRIX.md) · [`Core.Infrastructure/EGM.md`](../../../src/Core/Core.Infrastructure/EGM.md)

> **SECURITY & OPERATIONAL LAW:**
> - **Never** commit or paste real database passwords, JWT secrets, or live connection strings into documentation, git commits, or `appsettings.Production.json` (`SecretValidationExtensions.cs` and `scripe arch-check` rule `BE-045` fail closed on hardcoded production secrets). Replace every `<STRONG_GENERATED_PASSWORD>` and `<HOST>` placeholder exclusively inside your secret manager / Railway environment variables / interactive SQL session.
> - **Never** execute `scripe db rls setup-dev-role` against Production (`db-rls.ts` permanently blocks it in Production). Use the vetted production SQL blocks in Section 3 below.
> - **Never** drop RLS policies during an incident rollback; use the zero-DDL rollback procedure in Section 5.

---

## 1. Live `SCRIPE-Platform` (`rtpucujpmkkxbchwuokp`, PG `17.11`) Architecture Baseline

Read-only baseline inspection of live Supabase `SCRIPE-Platform` (`rtpucujpmkkxbchwuokp`, PostgreSQL `17.11`) established the exact starting posture prior to cutover:

| Dimension | Pre-Cutover Live Baseline | Target Post-Cutover Posture |
|---|---|---|
| **Engine & Hosting** | Supabase PostgreSQL `17.11` (`rtpucujpmkkxbchwuokp`) behind Supavisor (`:6543` Transaction / `:5432` Session & Direct) | Same engine with strict dual-port role separation (`:6543` `scripe_app` runtime vs `:5432` `postgres` migrator) |
| **Schema & Table Footprint** | **377 EF-mapped tables across 22 SCRIPE DbContexts** (plus `hangfire` operational tables & `public."__EFMigrationsHistory"` across 24 schemas) | **100% (`377 / 377`) EF-mapped tables** protected with `ENABLE` + `FORCE ROW LEVEL SECURITY` + fail-closed policies (`StrictTenant`, `HybridStrict`, `HybridGlobalInheritedRead`, `ChildParentScoped`, `PlatformInfraTenantScoped`, `CrossTenantIdentity`, `PlatformOnly`, `OutboxWriteAppend`, `PlatformGlobalWriteFenced`) + deny-all RLS on `public."__EFMigrationsHistory"`; `hangfire` schema granted to `scripe_app` |
| **Current RLS Coverage** | `0 / 377` EF-mapped tables have RLS enabled | `377 / 377` (`100%`) EF-mapped tables enforced (`0` unprotected `PlatformGlobal` tables) + deny-all RLS on `public."__EFMigrationsHistory"` |
| **`postgres` Role Privileges** | `rolsuper = false`, **`rolbypassrls = true`**, `rolcreaterole = true` | Retained **exclusively** for `Database__MigrationConnectionString` (`:5432`). Never used by Railway runtime traffic. |
| **Runtime Role (`scripe_app`)** | Not yet provisioned | Provisioned with `LOGIN NOCREATEDB NOCREATEROLE` (omitting `NOSUPERUSER`/`NOBYPASSRLS`/`NOREPLICATION` for managed `rolsuper=false` compatibility) + verified `rolsuper = false AND rolbypassrls = false` + explicit DML/sequence grants across all 23 operational schemas |
| **PostgREST `anon` / `authenticated` Exposure** | `USAGE = false` on all 23 SCRIPE/Hangfire schemas; **`USAGE = true` on `public`**, exposing `public."__EFMigrationsHistory"` | `REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM anon, authenticated, PUBLIC` + `ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA public REVOKE ALL ON TABLES FROM anon, authenticated` + `ENABLE ROW LEVEL SECURITY` (zero policies -> deny-all for PostgREST) |
| **Supabase Security Advisor (`0011_function_search_path_mutable`)** | **6 live warnings** on `identity.tr_guardian_*_fn()` functions (missing `SET search_path = ''`) | **0 warnings** — all **6** guardian trigger functions and all **6** `core.rls_*()` helper functions explicitly declare `SET search_path = ''` and schema-qualified references |

### 1.1 Complete 24-Schema Inventory

| # | Schema | Owning DbContext / Component | `anon` / `authenticated` `USAGE` | `scripe_app` Runtime Access | RLS Posture |
|---|---|---|---|---|---|
| 1 | `core` | `CoreDbContext` | `false` | `USAGE` + DML + sequences + `EXECUTE` on `core.rls_*()` | Platform infra tenant-scoped (`CoreSequenceCounters`) + RLS helper functions |
| 2 | `identity` | `IdentityDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / B2 / C / E (includes 6 `tr_guardian_*_fn` triggers) |
| 3 | `entitlements` | `EntitlementsDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C / D / E |
| 4 | `compliance` | `ComplianceDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C |
| 5 | `plugins` | `PluginsDbContext` | `false` | `USAGE` + DML + sequences | Tier A / D / E |
| 6 | `marketplace` | `MarketplaceDbContext` | `false` | `USAGE` + DML + sequences | Tier A / D |
| 7 | `analytics` | `AnalyticsDbContext` | `false` | `USAGE` + DML + sequences | Tier A |
| 8 | `catalogpricing` | `CatalogPricingDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C |
| 9 | `communication` | `CommunicationDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 |
| 10 | `customfields` | `CustomFieldsDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B2 (global-inherited read, tenant-fenced write) |
| 11 | `datatransfer` | `DataTransferDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 |
| 12 | `finance` | `FinanceDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C |
| 13 | `hrms` | `HrmsDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C |
| 14 | `integrations` | `IntegrationsDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C / E |
| 15 | `media` | `MediaDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / E |
| 16 | `organizationcore` | `OrganizationCoreDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C |
| 17 | `partykernel` | `PartyKernelDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C |
| 18 | `sportscore` | `SportsCoreDbContext` | `false` | `USAGE` + DML + sequences | Tier A / D (`Sports`, `Disciplines` global catalog) |
| 19 | `academy` | `AcademyDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C / E (public athlete card lookup via scoped elevation) |
| 20 | `venue` | `VenueDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C / E (guest booking token lookup via scoped elevation) |
| 21 | `workmanagement` | `WorkManagementDbContext` | `false` | `USAGE` + DML + sequences | Tier A / C |
| 22 | `crm` | `CRMDbContext` | `false` | `USAGE` + DML + sequences | Tier A / B1 / C |
| 23 | `hangfire` | Hangfire PostgreSQL Job Storage | `false` | `USAGE` + DML + sequences | Tier D platform infrastructure (exempt from tenant RLS) |
| 24 | `public` | EF Core Migration History ONLY (`"__EFMigrationsHistory"`) | `true` (default) | **None** (denied; `postgres` migrator only) | `REVOKE ALL` from `anon, authenticated, PUBLIC` + `ENABLE ROW LEVEL SECURITY` (zero policies -> deny-all) |

### 1.2 Why `postgres` Silently Defeats RLS on Supabase

Even though Supabase restricts `postgres` to `rolsuper = false`, `postgres` still holds **`rolbypassrls = true`**. In PostgreSQL, any role with `rolbypassrls = true` bypasses **every** RLS policy — including tables configured with `FORCE ROW LEVEL SECURITY`. Consequently:
1. `RlsRuntimeRoleVerifier` (`Core.Infrastructure/RowLevelSecurity/RlsRuntimeRoleVerifier.cs`) explicitly checks **`r.rolsuper OR r.rolbypassrls`** on PostgreSQL and refuses to boot in `Enforce` mode if either flag is `true`.
2. Because Supabase's `postgres` role has **`rolcreaterole = true`** (with `rolsuper = false`), it can create `scripe_app` (`LOGIN NOCREATEDB NOCREATEROLE`, omitting `NOSUPERUSER`/`NOBYPASSRLS`/`NOREPLICATION` clauses that PostgreSQL restricts to superusers) — which defaults to `rolsuper = false, rolbypassrls = false` — verify both flags explicitly, and issue all schema grants + `ALTER DEFAULT PRIVILEGES FOR ROLE postgres` cleanly without superuser escalation.

---

## 2. Dual Connection String Topology for Railway (`api.scripe.org`)

`DatabaseOptions` (`Core.Infrastructure/Database/DatabaseOptions.cs`) separates runtime application traffic from privileged DDL/migration operations via two distinct connection strings:

```text
                        ┌──────────────────────────────────────────────────────┐
                        │        Railway Backend (api.scripe.org :8080)        │
                        │   SCRIPE .NET 10 Host + Scoped RLS Interceptors      │
                        └───────────────┬───────────────────────┬──────────────┘
                                        │                       │
        Database__ConnectionString      │                       │  Database__MigrationConnectionString
        (Runtime API + Workers)         │                       │  (DDL / EF Migrations / Seeding / RLS Apply)
        No Reset On Close=true          │                       │  Session-pinned DDL ONLY
        Max Auto Prepare=0              │                       │
                                        ▼                       ▼
                     ┌──────────────────────────────┐  ┌──────────────────────────────┐
                     │ Supavisor Transaction Mode   │  │ Direct PG / Supavisor Session│
                     │ Host: *.pooler.supabase.com  │  │ Host: db.rtpucujpmkkxbchwuokp│
                     │ Port: 6543                   │  │       .supabase.co (or pooler) │
                     │ User: scripe_app.            │  │ Port: 5432                   │
                     │       rtpucujpmkkxbchwuokp   │  │ User: postgres               │
                     │ Posture: NOSUPERUSER         │  │ Posture: rolbypassrls=true   │
                     │          NOBYPASSRLS         │  │          schema owner        │
                     └──────────────┬───────────────┘  └──────────────┬───────────────┘
                                    │                                 │
                                    └────────────────┬────────────────┘
                                                     ▼
                                    ┌────────────────────────────────┐
                                    │ Supabase SCRIPE-Platform       │
                                    │ PostgreSQL 17.11 (377 tables)  │
                                    │ ENABLE + FORCE RLS enforced    │
                                    └────────────────────────────────┘
```

### 2.1 Exact Railway Environment Variable Contract

| Railway Environment Variable | Target Endpoint & Port | Database Principal | Exclusive Consumers & Required Settings |
|---|---|---|---|
| `Database__ConnectionString` | Supavisor **Transaction Mode** (`:6543`) | `scripe_app.rtpucujpmkkxbchwuokp` (`rolsuper=false, rolbypassrls=false`) | All live HTTP API requests, AstraFlow handlers, Hangfire worker DML, `SequenceGenerator`, and `RlsRuntimeRoleVerifier`. **MUST** include `No Reset On Close=true;Max Auto Prepare=0;SSL Mode=VerifyFull;` (or `SSL Mode=Require` if custom CA bundle is unavailable; see TLS note below). |
| `Database__MigrationConnectionString` | **Supavisor Session Mode (`:5432` IPv4)** or Direct PostgreSQL (`:5432` IPv6) — **NEVER `:6543`** | `postgres.rtpucujpmkkxbchwuokp` (Supavisor Session Mode `:5432` IPv4 — recommended for Railway!) or `postgres` (Direct `:5432` IPv6) | Used **exclusively** by EF Core migrations (`scripe db update`), `scripe db seed`, `OutboxTableInitializer`, `GuardianTriggerSeeder`, and `scripe db rls apply`. |
| `Database__RowLevelSecurity__Enabled` | — | — | `true` (default in C# `RowLevelSecurityOptions`) |
| `Database__RowLevelSecurity__EnforcementMode` | — | — | `Audit` during Phase 1–2; **`Enforce`** from Phase 3 onward (default in C#) |
| `Database__RowLevelSecurity__VerifyRuntimeRoleOnStartup` | — | — | `true` (probes `rolsuper OR rolbypassrls` on startup via `RlsRuntimeRoleVerifier`) |
| `Database__RowLevelSecurity__AllowUnrestrictedRuntimeRoleInDevelopment` | — | — | `false` (ignored outside `Development`; keep explicitly `false` in Production) |

### 2.2 Canonical Connection String Templates (Placeholder Credentials Only)

```ini
# Runtime connection — Supavisor Transaction Mode (:6543) as least-privilege scripe_app
# Note: Supavisor requires "<pg_role>.<project_ref>" as the Username.
Database__ConnectionString="Host=aws-0-<REGION>.pooler.supabase.com;Port=6543;Database=postgres;Username=scripe_app.rtpucujpmkkxbchwuokp;Password=<STRONG_GENERATED_PASSWORD>;SSL Mode=VerifyFull;Root Certificate=/etc/ssl/certs/supabase-ca.crt;No Reset On Close=true;Max Auto Prepare=0;Pooling=true;Maximum Pool Size=50;"

# Migration / DDL connection (RECOMMENDED for Railway IPv4 egress) — Supavisor Session Mode (:5432)
# Railway workloads use IPv4 egress by default, whereas db.<ref>.supabase.co is IPv6-only without the IPv4 add-on.
# NEVER point MigrationConnectionString to :6543 (Supavisor transaction pooling breaks DDL locks & advisory locks).
Database__MigrationConnectionString="Host=aws-0-<REGION>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.rtpucujpmkkxbchwuokp;Password=<STRONG_GENERATED_POSTGRES_PASSWORD>;SSL Mode=VerifyFull;Root Certificate=/etc/ssl/certs/supabase-ca.crt;"

# Alternative Migration / DDL connection (ONLY if IPv6 or Supabase IPv4 Direct Add-on is enabled):
# Database__MigrationConnectionString="Host=db.rtpucujpmkkxbchwuokp.supabase.co;Port=5432;Database=postgres;Username=postgres;Password=<STRONG_GENERATED_POSTGRES_PASSWORD>;SSL Mode=VerifyFull;Root Certificate=/etc/ssl/certs/supabase-ca.crt;"
```

> **Npgsql 8+ TLS Hardening Note (`SSL Mode=VerifyFull`):** In Npgsql 8 and later, `SSL Mode=Require` encrypts the transport channel **without** validating the server certificate chain or hostname (and `Trust Server Certificate=false` is ignored under `SSL Mode=Require` in Npgsql 8+). For strict MITM protection in Production, mount the Supabase project CA certificate (`prod-ca-2021.crt`) into the container (e.g., `/etc/ssl/certs/supabase-ca.crt`) and configure `SSL Mode=VerifyFull;Root Certificate=/etc/ssl/certs/supabase-ca.crt;`. If using the system trust store without a custom CA file during staging, `SSL Mode=Require` still enforces encrypted TLS transport, but `VerifyFull` is strongly recommended for Production.

### 2.3 Why `No Reset On Close=true;Max Auto Prepare=0;` Is Mandatory on `:6543`

1. **Zero Session Bleed with `No Reset On Close=true`:** `RlsProviderSqlAdapter.PostgreSqlApplySql` stamps all 5 session GUCs (`app.current_tenant_id`, `app.home_tenant_id`, `app.allowed_tenant_ids`, `app.is_platform_scope`, `app.rls_bypass`) strictly with `pg_catalog.set_config(..., true)` (`is_local = true`). Explicit transactions stamp once in `RlsDbTransactionInterceptor.TransactionStarted[Async]`, while standalone non-transactional commands are wrapped in an interceptor-owned ADO.NET `DbTransaction` by `RlsDbCommandInterceptor` (committed on `DataReaderDisposing`/`ScalarExecuted`/`NonQueryExecuted`, rolled back on `CommandFailed`/`CommandCanceled`). Because every GUC automatically expires at `COMMIT`/`ROLLBACK`, `No Reset On Close=true` avoids redundant `DISCARD ALL` round-trips against Supavisor with **zero cross-tenant bleed**.
2. **Zero Prepared-Statement Collisions with `Max Auto Prepare=0`:** Supavisor Transaction Mode (`:6543`) multiplexes client sessions across different physical PostgreSQL backend processes between transactions. Disabling Npgsql auto-prepare (`Max Auto Prepare=0`) prevents `prepared statement "_p1" does not exist` / `already exists` errors when backend slots rotate.
3. **Production Secret Guardrails:** `SecretValidationExtensions.cs` crashes startup if `Database:ConnectionString` or `Database:MigrationConnectionString` (or any module override) is baked into `appsettings.Production.json`, and `scripe arch-check` (`BE-045`) blocks committing `MigrationConnectionString`, `Username=postgres`, or `User Id=sa` in production config files.

---

## 3. Idempotent SQL Provisioning Blocks (Supabase `SCRIPE-Platform`)

Execute Blocks 1 through 4 in order against `SCRIPE-Platform` (`rtpucujpmkkxbchwuokp`) connected as **`postgres`** over **Direct / Session Mode (`:5432`)** (or via the Supabase SQL Editor). Every statement is **idempotent** and safe to re-run.

> **Password Hygiene:** Generate a 32+ character cryptographically random password (URL-safe / alphanumeric + safe punctuation without `;` or quotes) in your secret manager and substitute `<STRONG_GENERATED_PASSWORD>` in Block 1 immediately prior to execution. Store it directly in Railway `Database__ConnectionString` and never save the substituted SQL to disk.

### Block 1 — Provision `scripe_app` (`rolsuper=false, rolbypassrls=false`) + Grants Across All 23 Schemas + `ALTER DEFAULT PRIVILEGES`

> **Supabase Managed PostgreSQL Compatibility:** Because Supabase's `postgres` role has `rolsuper = false`, explicitly specifying `NOSUPERUSER`, `NOBYPASSRLS`, or `NOREPLICATION` in `CREATE ROLE` / `ALTER ROLE` fails with `ERROR: permission denied to create role` / `must be superuser`. Omit those superuser-only clauses (`CREATE ROLE scripe_app WITH LOGIN NOCREATEDB NOCREATEROLE`) — PostgreSQL defaults newly created roles to `rolsuper = false, rolbypassrls = false, rolreplication = false` — and immediately enforce the automated post-check assertion below!

```sql
-- ============================================================================
-- BLOCK 1: Provision least-privilege runtime role `scripe_app` (Idempotent)
-- Target: Supabase SCRIPE-Platform (rtpucujpmkkxbchwuokp, PostgreSQL 17.11)
-- Execute as: `postgres` on Direct/Session Mode (:5432)
-- ============================================================================

DO $$
DECLARE
    v_super boolean := true;
    v_bypass boolean := true;
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = 'scripe_app'
    ) THEN
        CREATE ROLE scripe_app WITH
            LOGIN
            NOCREATEDB
            NOCREATEROLE
            CONNECTION LIMIT -1
            PASSWORD '<STRONG_GENERATED_PASSWORD>';
    ELSE
        -- Enforce least-privilege posture if role already exists (does not rotate password unless altered separately)
        ALTER ROLE scripe_app WITH
            LOGIN
            NOCREATEDB
            NOCREATEROLE;
    END IF;

    -- Automated fail-closed post-check: abort immediately if rolsuper OR rolbypassrls is true
    SELECT r.rolsuper, r.rolbypassrls
    INTO v_super, v_bypass
    FROM pg_catalog.pg_roles r
    WHERE r.rolname = 'scripe_app';

    IF v_super OR v_bypass THEN
        RAISE EXCEPTION 'SECURITY FATAL: scripe_app has unsafe privileges (rolsuper=%, rolbypassrls=%).', v_super, v_bypass;
    END IF;
END $$;

-- Allow connection to the Supabase `postgres` database
GRANT CONNECT ON DATABASE postgres TO scripe_app;

-- Ensure scripe_app has NO privileges on `public` (prevents access to __EFMigrationsHistory or stray objects)
REVOKE CREATE ON SCHEMA public FROM scripe_app;

-- Grant USAGE, DML, sequence access, and default privileges across all 23 SCRIPE + Hangfire schemas
DO $$
DECLARE
    v_schema text;
    v_schemas text[] := ARRAY[
        'core',
        'identity',
        'entitlements',
        'compliance',
        'plugins',
        'marketplace',
        'analytics',
        'catalogpricing',
        'communication',
        'customfields',
        'datatransfer',
        'finance',
        'hrms',
        'integrations',
        'media',
        'organizationcore',
        'partykernel',
        'sportscore',
        'academy',
        'venue',
        'workmanagement',
        'crm',
        'hangfire'
    ];
BEGIN
    FOREACH v_schema IN ARRAY v_schemas
    LOOP
        IF EXISTS (
            SELECT 1 FROM pg_catalog.pg_namespace WHERE nspname = v_schema
        ) THEN
            -- Schema traversal (NO CREATE privilege -> scripe_app cannot execute DDL)
            EXECUTE format('GRANT USAGE ON SCHEMA %I TO scripe_app', v_schema);

            -- Existing tables & sequences
            EXECUTE format(
                'GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO scripe_app',
                v_schema
            );
            EXECUTE format(
                'GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA %I TO scripe_app',
                v_schema
            );

            -- Future tables & sequences created by EF Core migrations running as `postgres`
            EXECUTE format(
                'ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA %I GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO scripe_app',
                v_schema
            );
            EXECUTE format(
                'ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA %I GRANT USAGE, SELECT ON SEQUENCES TO scripe_app',
                v_schema
            );
        ELSE
            RAISE NOTICE 'Schema % not present yet; re-run Block 1 after initial migration if created later.', v_schema;
        END IF;
    END LOOP;
END $$;

-- Read-only verification: MUST return rolsuper = false AND rolbypassrls = false
SELECT
    rolname,
    rolcanlogin,
    rolsuper,
    rolbypassrls,
    rolcreatedb,
    rolcreaterole
FROM pg_catalog.pg_roles
WHERE rolname IN ('postgres', 'scripe_app')
ORDER BY rolname;
```

### Block 2 — Lock Down `public."__EFMigrationsHistory"` Against PostgREST (`anon` / `authenticated` / `PUBLIC`)

```sql
-- ============================================================================
-- BLOCK 2: Harden `public."__EFMigrationsHistory"` (Idempotent)
-- Eliminates PostgREST anon/authenticated exposure on the `public` schema.
-- Zero RLS policies are attached -> deny-all to any non-bypass role, while
-- `postgres` (Database__MigrationConnectionString) retains full migration access.
-- ============================================================================

REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM anon, authenticated, PUBLIC;
REVOKE ALL ON TABLE public."__EFMigrationsHistory" FROM scripe_app;

-- Prevent future tables created in `public` by `postgres` from inheriting PostgREST anon/authenticated grants
ALTER DEFAULT PRIVILEGES FOR ROLE postgres IN SCHEMA public
    REVOKE ALL ON TABLES FROM anon, authenticated;

ALTER TABLE public."__EFMigrationsHistory" ENABLE ROW LEVEL SECURITY;

-- Read-only verification: rowsecurity MUST be true and anon/authenticated grants MUST be empty
SELECT
    c.relname AS table_name,
    c.relrowsecurity AS rls_enabled,
    COALESCE(
        (
            SELECT string_agg(grantee || ':' || privilege_type, ', ' ORDER BY grantee, privilege_type)
            FROM information_schema.role_table_grants
            WHERE table_schema = 'public'
              AND table_name = '__EFMigrationsHistory'
              AND grantee IN ('anon', 'authenticated', 'PUBLIC', 'scripe_app')
        ),
        'NONE (HARDENED)'
    ) AS unprivileged_grants
FROM pg_catalog.pg_class c
JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'public'
  AND c.relname = '__EFMigrationsHistory';
```

### Block 3 — Harden All 6 `identity.tr_guardian_*_fn()` Functions (`SET search_path = ''`)

Applies `SET search_path = ''` to all 6 Guardian trigger functions (matching `GuardianTriggerSeeder.Postgres.cs`), eliminating all 6 live Supabase Security Advisor `0011_function_search_path_mutable` warnings.

> **RLS + Guardian Trigger Coupling Note:** `tr_guardian_roleperm_insert_fn` and `tr_guardian_roleperm_delete_fn` execute as `SECURITY INVOKER` and query `"identity".roles WHERE id = NEW.role_id` / `OLD.role_id`. Because `identity.roles` is classified as **Tier B2 (`HybridGlobalInheritedRead`)** (`tenant_id = core.rls_current_tenant_id() OR tenant_id IS NULL`), `scripe_app` can cleanly evaluate lock checks for both tenant-owned roles and inherited global roles under enforced RLS.

```sql
-- ============================================================================
-- BLOCK 3: Fix all 6 Supabase Security Advisor `0011_function_search_path_mutable`
-- warnings on `identity.tr_guardian_*_fn()` (Idempotent)
-- Matches SCRIPE-Backend/src/Modules/Identity/.../GuardianTriggerSeeder.Postgres.cs
-- ============================================================================

ALTER FUNCTION "identity".tr_guardian_admin_delete_fn() SET search_path = '';
ALTER FUNCTION "identity".tr_guardian_role_delete_fn() SET search_path = '';
ALTER FUNCTION "identity".tr_guardian_roleperm_insert_fn() SET search_path = '';
ALTER FUNCTION "identity".tr_guardian_roleperm_delete_fn() SET search_path = '';
ALTER FUNCTION "identity".tr_guardian_tenant_delete_fn() SET search_path = '';
ALTER FUNCTION "identity".tr_guardian_tenant_update_fn() SET search_path = '';

-- Read-only verification: all 6 functions MUST show `search_path=` in proconfig
SELECT
    n.nspname AS schema_name,
    p.proname AS function_name,
    p.proconfig AS function_config
FROM pg_catalog.pg_proc p
JOIN pg_catalog.pg_namespace n ON n.oid = p.pronamespace
WHERE n.nspname = 'identity'
  AND p.proname LIKE 'tr_guardian_%_fn'
ORDER BY p.proname;
```

### Block 4 — Provision `core.rls_*()` Helper Functions + Apply Provider RLS Policies

All **6** helper functions align 1:1 with the 5 transaction-local GUCs stamped by `RlsProviderSqlAdapter.PostgreSqlApplySql` (5 core GUC readers + `core.rls_bypass_active()` compatibility alias). Declaring them `LANGUAGE sql STABLE PARALLEL SAFE SET search_path = ''` with explicit `pg_catalog.` calls guarantees:
- **Zero Supabase Security Advisor warnings** (`search_path` is immutably locked to `''`).
- **PostgreSQL Planner Inlining (`InitPlan`):** PostgreSQL evaluates `STABLE` SQL expressions once per statement rather than per row, preserving existing tenant B-tree `Index Scan` / `Bitmap Index Scan` plans without `Seq Scan` regressions.

```sql
-- ============================================================================
-- BLOCK 4: Provision `core.rls_*()` STABLE PARALLEL SAFE helper functions
-- All calls are pg_catalog-qualified with SET search_path = '' (0 Advisor warnings)
-- ============================================================================

CREATE SCHEMA IF NOT EXISTS core;
GRANT USAGE ON SCHEMA core TO scripe_app;

-- 1. Active effective tenant UUID (NULL when unset or empty -> fail-closed)
CREATE OR REPLACE FUNCTION core.rls_current_tenant_id()
RETURNS pg_catalog.uuid
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT NULLIF(
        pg_catalog.btrim(pg_catalog.current_setting('app.current_tenant_id', true)),
        ''
    )::pg_catalog.uuid;
$$;

-- 2. Authenticated actor's immutable home tenant UUID from JWT claims
CREATE OR REPLACE FUNCTION core.rls_home_tenant_id()
RETURNS pg_catalog.uuid
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT NULLIF(
        pg_catalog.btrim(pg_catalog.current_setting('app.home_tenant_id', true)),
        ''
    )::pg_catalog.uuid;
$$;

-- 3. Verified allowed tenant UUID array for read-only hierarchical queries
CREATE OR REPLACE FUNCTION core.rls_allowed_tenant_ids()
RETURNS pg_catalog.uuid[]
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT CASE
        WHEN NULLIF(
            pg_catalog.btrim(pg_catalog.current_setting('app.allowed_tenant_ids', true)),
            ''
        ) IS NULL THEN ARRAY[]::pg_catalog.uuid[]
        ELSE pg_catalog.string_to_array(
            pg_catalog.btrim(pg_catalog.current_setting('app.allowed_tenant_ids', true)),
            ','
        )::pg_catalog.uuid[]
    END;
$$;

-- 4. True ONLY for authenticated platform administrators without tenant drill-down
CREATE OR REPLACE FUNCTION core.rls_is_platform_scope()
RETURNS pg_catalog.bool
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT COALESCE(
        pg_catalog.current_setting('app.is_platform_scope', true),
        'false'
    ) = 'true';
$$;

-- 5. True ONLY when an audited IRlsElevationScope / SeedingScope is active
CREATE OR REPLACE FUNCTION core.rls_is_bypass()
RETURNS pg_catalog.bool
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT COALESCE(
        pg_catalog.current_setting('app.rls_bypass', true),
        'false'
    ) = 'true';
$$;

-- 6. Compatibility alias for core.rls_is_bypass()
CREATE OR REPLACE FUNCTION core.rls_bypass_active()
RETURNS pg_catalog.bool
LANGUAGE sql
STABLE
PARALLEL SAFE
SET search_path = ''
AS $$
    SELECT COALESCE(
        pg_catalog.current_setting('app.rls_bypass', true),
        'false'
    ) = 'true';
$$;

-- Restrict EXECUTE strictly to runtime role `scripe_app` (revoke PUBLIC/anon/authenticated)
REVOKE ALL ON FUNCTION core.rls_current_tenant_id() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION core.rls_home_tenant_id() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION core.rls_allowed_tenant_ids() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION core.rls_is_platform_scope() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION core.rls_is_bypass() FROM PUBLIC, anon, authenticated;
REVOKE ALL ON FUNCTION core.rls_bypass_active() FROM PUBLIC, anon, authenticated;

GRANT EXECUTE ON FUNCTION core.rls_current_tenant_id() TO scripe_app;
GRANT EXECUTE ON FUNCTION core.rls_home_tenant_id() TO scripe_app;
GRANT EXECUTE ON FUNCTION core.rls_allowed_tenant_ids() TO scripe_app;
GRANT EXECUTE ON FUNCTION core.rls_is_platform_scope() TO scripe_app;
GRANT EXECUTE ON FUNCTION core.rls_is_bypass() TO scripe_app;
GRANT EXECUTE ON FUNCTION core.rls_bypass_active() TO scripe_app;

-- Read-only verification: confirm all 6 helpers exist with STABLE + PARALLEL SAFE + search_path=''
SELECT
    p.proname AS function_name,
    p.provolatile AS volatility,
    p.proparallel AS parallel_safety,
    p.proconfig AS function_config
FROM pg_catalog.pg_proc p
JOIN pg_catalog.pg_namespace n ON n.oid = p.pronamespace
WHERE n.nspname = 'core'
  AND p.proname LIKE 'rls_%'
ORDER BY p.proname;
```

#### Apply All Module RLS Policies & `FORCE ROW LEVEL SECURITY` via SCRIPE CLI

With `Database__MigrationConnectionString` pointing to Direct/Session Mode (`:5432`) as `postgres`, first preview the compiled EF `IModel` DDL and then apply idempotently:

```bash
# 1. Dry-run preview (zero database mutations)
scripe db rls apply --all -e production --mode enforce --dry-run

# 2. Apply ENABLE + FORCE ROW LEVEL SECURITY and all 377/377 EF-mapped table policies across all 22 DbContexts
scripe db rls apply --all -e production --mode enforce --confirm
```

---

## 4. Zero-Downtime 4-Phase Cutover Sequence

### Pre-Flight Prerequisites (Before Phase 1)
- [ ] Capture a verified Supabase backup / restore point (`scripe db backup --all -e production` or Supabase Dashboard snapshot).
- [ ] Confirm CI gates pass on the release commit: `scripe build backend` (`0` errors), `scripe arch-check --target backend` (`0` criticals across `BE-043`, `BE-044`, `BE-045`), `scripe db diff --all-providers` (`0` drift), and `Category=RlsVerification` PostgreSQL integration suite (`100%` pass).
- [ ] Confirm any pending Tier C denormalization migrations (`Integrations`, `Entitlements`, `Compliance`, `Identity` — generated cleanly via `scripe db add-migration` with zero raw SQL) have been applied via `scripe db update --all -e production` over `:5432` (`postgres`), and run `scripe db seed -e production` (executing the EF Core LINQ Tier C backfill seeders and orphan guards) before applying RLS policies.

---

### Phase 1 — Deploy RLS-Enabled Code & Apply Policies While Railway Still Connects as `postgres` (Zero User Impact)

Because Railway's `Database__ConnectionString` still uses `postgres` (`rolbypassrls = true`) during Phase 1, enabling RLS policies and `FORCE ROW LEVEL SECURITY` on all tables has **zero breaking effect on live production users** while allowing the new interceptor pipeline and `Audit` mode telemetry to warm up under real traffic.

1. Set the following Railway production variables (keeping existing `Database__ConnectionString` on `postgres` temporarily):
   - `Database__MigrationConnectionString` = Direct/Session `:5432` as `postgres`
   - `Database__RowLevelSecurity__Enabled=true`
   - `Database__RowLevelSecurity__EnforcementMode=Audit`
   - `Database__RowLevelSecurity__VerifyRuntimeRoleOnStartup=true`
   - `Database__RowLevelSecurity__AllowUnrestrictedRuntimeRoleInDevelopment=false`
2. Deploy the release build to Railway (`api.scripe.org`).
   - Confirm startup logs emit `RLS AUDIT WARNING: Database runtime principal 'postgres' on PostgreSql has RLS-bypassing privileges (rolsuper=false, rolbypassrls=true)` (expected in Phase 1) and `/health/ready` returns `200 OK`.
3. Execute **SQL Blocks 1, 2, 3, and 4** (Section 3) as `postgres` on `:5432`.
4. Run `scripe db rls apply --all -e production --mode enforce --dry-run` -> inspect output -> run `scripe db rls apply --all -e production --mode enforce --confirm`.
   *(If you prefer starting with permissive DB policies on staging before promoting to `enforce`, you may run `--mode audit`, but you **MUST** apply `--mode enforce --confirm` prior to Phase 3!)*
5. Monitor Railway logs for 15–30 minutes for any unexpected `RLS AUDIT VIOLATION` entries from `TenantWriteGuardInterceptor` or `RlsDbCommandInterceptor` errors.

**Exit Criteria:** All 23 schemas granted to `scripe_app`, `public."__EFMigrationsHistory"` hardened, all 6 guardian functions updated, all 6 `core.rls_*()` functions installed, all 377/377 table RLS policies applied, and zero `RLS AUDIT VIOLATION` warnings in live traffic.

---

### Phase 2 — `Audit` Mode Smoke Verification on Staging / Canary Replica Under `scripe_app`

Validate real `scripe_app` (`NOSUPERUSER NOBYPASSRLS`) + Supavisor `:6543` execution against a staging environment or isolated Railway canary service before flipping primary production traffic.

1. Configure the staging / canary replica with:
   - `Database__ConnectionString` = Supavisor Transaction Mode (`:6543`) as `scripe_app.rtpucujpmkkxbchwuokp` with `No Reset On Close=true;Max Auto Prepare=0;SSL Mode=Require;`
   - `Database__MigrationConnectionString` = Direct/Session (`:5432`) as `postgres`
   - `Database__RowLevelSecurity__Enabled=true`
   - `Database__RowLevelSecurity__EnforcementMode=Audit`
   - `Database__RowLevelSecurity__VerifyRuntimeRoleOnStartup=true`
2. Confirm startup log emits:
   ```text
   RLS runtime role verification passed: Provider=PostgreSql, Principal=scripe_app, Detail=rolsuper=false, rolbypassrls=false
   ```
3. Execute end-to-end smoke verification across all 7 principal & runtime paths:
   - [ ] **Tenant Admin CRUD:** Read/create/update/delete on Tier A (`crm.leads`, `venue.reservations`), Tier B1, Tier B2 (`customfields.custom_fields` reading global + own, writing own only), and Tier C child tables (`entitlements.invoice_line_items`, `integrations.webhook_delivery_logs`).
   - [ ] **Platform Admin (`TenantId == null`, no header):** Reads/writes platform-scoped rows (`TenantId IS NULL`) and authorized cross-tenant listings without leaking into tenant contexts.
   - [ ] **Parent-to-Child Drill-Down (`X-Tenant-Context` + Hierarchy):** Verifies descendant tenant reads via `core.rls_allowed_tenant_ids()` and zero sibling tenant visibility.
   - [ ] **Standing `TenantMembership`:** Confirms access strictly to `MemberTenantId` with zero home-tenant leakage.
   - [ ] **Anonymous Pre-Auth & External Ingress:** Admin/User login, custom-domain branding resolution, OIDC/SAML callback, PAT/`X-API-Key` auth, and Stripe/Paymob webhook delivery.
   - [ ] **Guardian Trigger Interaction:** Grant/revoke a permission on a role (`identity.role_permissions`) to verify `tr_guardian_roleperm_insert_fn` / `tr_guardian_roleperm_delete_fn` succeed under `scripe_app` + `SET search_path = ''`.
   - [ ] **Background Jobs & Raw ADO.NET Sequences:** Hangfire job execution (`hangfire` schema DML) and `SequenceGenerator` (`core.core_sequence_counters`).
4. Verify zero `RLS AUDIT VIOLATION`, zero `42501 permission denied`, zero `prepared statement ... does not exist`, and zero `NpgsqlOperationInProgressException` errors in logs.

**Exit Criteria:** 100% green smoke pass across all 7 execution paths under `scripe_app` on `:6543`.

---

### Phase 3 — Production Cutover to `scripe_app` + `EnforcementMode=Enforce`

> **CRITICAL PRE-CUTOVER GATE:** You **MUST** apply enforced database RLS policies (`ENABLE + FORCE ROW LEVEL SECURITY` with non-permissive policies on all 377/377 tables) **BEFORE** flipping Railway to `Database__RowLevelSecurity__EnforcementMode=Enforce`! Never leave `--mode audit` policies in PostgreSQL while flipping Railway to `Enforce`.

1. Execute and confirm enforced database policies over `:5432` (`postgres` / `Database__MigrationConnectionString`):
   ```bash
   scripe db rls apply --all -e production --mode enforce --confirm
   scripe db rls status --all -e production --json
   # Confirm coveragePercent == 100 across all 22 modules (377/377 protected & forced tables)
   ```
2. Update Railway production environment variables atomically in a single deployment batch:
   - `Database__ConnectionString` = Supavisor Transaction Mode (`:6543`) as `scripe_app.rtpucujpmkkxbchwuokp` with `No Reset On Close=true;Max Auto Prepare=0;SSL Mode=VerifyFull;Root Certificate=/etc/ssl/certs/supabase-ca.crt;`
   - `Database__MigrationConnectionString` = Supavisor Session Mode (`:5432` IPv4) as `postgres.rtpucujpmkkxbchwuokp` (or Direct `:5432`)
   - `Database__RowLevelSecurity__Enabled=true`
   - `Database__RowLevelSecurity__EnforcementMode=Enforce`
   - `Database__RowLevelSecurity__VerifyRuntimeRoleOnStartup=true`
   - `Database__RowLevelSecurity__AllowUnrestrictedRuntimeRoleInDevelopment=false`
3. Trigger Railway rolling deployment (zero-downtime blue/green health-checked swap against `/health/ready`).
4. Watch startup logs on the new replica(s):
   - Confirm `RLS runtime role verification passed: Provider=PostgreSql, Principal=scripe_app, Detail=rolsuper=false, rolbypassrls=false`.
   - Confirm `/health/ready` returns `200 OK` (and `curl -fsS https://api.scripe.org/health/ready` succeeds).
5. Monitor error rates (`403` / `500`), p95 DB latency, and `TenantIsolationViolationException` logs for 30 minutes.

---

### Phase 4 — Post-Cutover Verification & Supabase Security Advisor 0-Warning Check

Run both automated CLI verification and direct read-only database/advisor checks:

#### 4.1 SCRIPE CLI Verification Gates

```bash
# 1. Inspect per-module RLS coverage & runtime role posture
scripe db rls status --all -e production --json

# 2. Live fail-closed verification:
#    (a) rolsuper = false AND rolbypassrls = false on scripe_app
#    (b) 100% Tier A/B/C tables have ENABLE + FORCE ROW LEVEL SECURITY + active policies
#    (c) Canary query with unset context returns 0 rows
scripe db rls verify --all -e production --json
```

#### 4.2 Direct Read-Only SQL Audit Queries (Supabase SQL Editor / `psql`)

```sql
-- 1. Verify RLS enablement + FORCE ROW LEVEL SECURITY coverage across all 24 schemas
SELECT
    n.nspname AS schema_name,
    COUNT(*) AS total_tables,
    COUNT(*) FILTER (WHERE c.relrowsecurity) AS rls_enabled_tables,
    COUNT(*) FILTER (WHERE c.relforcerowsecurity) AS rls_forced_tables
FROM pg_catalog.pg_class c
JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
WHERE c.relkind = 'r'
  AND n.nspname NOT IN ('pg_catalog', 'information_schema', 'auth', 'storage', 'realtime', 'vault', 'extensions', 'supabase_migrations', 'graphql', 'graphql_public', 'pgsodium', 'pgbouncer', 'net')
GROUP BY n.nspname
ORDER BY n.nspname;

-- 2. Verify zero SECURITY INVOKER / trigger functions in SCRIPE schemas lack fixed search_path
SELECT
    n.nspname AS schema_name,
    p.proname AS function_name,
    p.proconfig
FROM pg_catalog.pg_proc p
JOIN pg_catalog.pg_namespace n ON n.oid = p.pronamespace
WHERE n.nspname IN ('core', 'identity')
  AND (p.proname LIKE 'tr_guardian_%_fn' OR p.proname LIKE 'rls_%')
  AND (p.proconfig IS NULL OR NOT ('search_path=' = ANY (p.proconfig)))
ORDER BY n.nspname, p.proname;
-- Expected: 0 rows

-- 3. Canary fail-closed check (run as `scripe_app` with NO app.* GUC set -> MUST return 0)
-- SET ROLE scripe_app;
-- SELECT count(*) FROM identity.admins;
-- RESET ROLE;
```

#### 4.3 Supabase Security Advisor Check

Open **Supabase Dashboard -> `SCRIPE-Platform` (`rtpucujpmkkxbchwuokp`) -> Advisors -> Security Advisor** (or run the Supabase Security Advisor lint) and confirm:
- [ ] **`0011_function_search_path_mutable`:** **0 warnings** (all **6** `identity.tr_guardian_*_fn` + **6** `core.rls_*()` functions clean).
- [ ] **`0013_rls_disabled_in_public`:** **0 warnings** (`public."__EFMigrationsHistory"` has RLS enabled and `anon`/`authenticated`/`PUBLIC` revoked, plus `ALTER DEFAULT PRIVILEGES` revoked for `public`).
- [ ] **0 unprotected EF-mapped tables** (`377 / 377` protected & forced across all 22 SCRIPE DbContexts).

---

## 5. Instant Rollback Playbook (Zero DDL Churn — Never Drop Policies)

If an unforeseen regression appears after Phase 3 (for example, an uninstrumented pre-auth query or background worker missing an explicit `IRlsElevationScope`), **do NOT drop RLS policies or disable `ROW LEVEL SECURITY` on tables**. Roll back purely through Railway environment variables in under 30 seconds:

### Level 1 Rollback — Soften App Write-Guard & Startup Role Gate Only (~15 seconds)
Use when DB-layer RLS is healthy but an application-layer `TenantWriteGuardInterceptor` edge case blocks a legitimate write:
1. In Railway production variables, set:
   ```ini
   Database__RowLevelSecurity__EnforcementMode=Audit
   ```
2. Redeploy.
   - Effect: `scripe_app` and PostgreSQL DB-layer RLS policies remain **active and enforcing**, while `TenantWriteGuardInterceptor` logs `RLS AUDIT VIOLATION` warnings instead of throwing `TenantIsolationViolationException` (`403 Forbidden`).

### Level 2 Rollback — Immediate Full DB-RLS Transparency Without Dropping Policies (~30 seconds)
Use when an uninstrumented query path is returning empty rows or `42501` under `scripe_app` in Production:
1. In Railway production variables, update **both** values atomically:
   ```ini
   Database__ConnectionString="Host=aws-0-<REGION>.pooler.supabase.com;Port=6543;Database=postgres;Username=postgres.rtpucujpmkkxbchwuokp;Password=<STRONG_GENERATED_POSTGRES_PASSWORD>;SSL Mode=Require;Trust Server Certificate=false;No Reset On Close=true;Max Auto Prepare=0;Pooling=true;Maximum Pool Size=50;"
   Database__RowLevelSecurity__EnforcementMode=Audit
   ```
2. Redeploy.
   - Effect: Because Supabase's `postgres` principal holds `rolbypassrls = true`, PostgreSQL immediately treats every RLS policy as transparent, and `EnforcementMode=Audit` prevents `RlsRuntimeRoleVerifier` from blocking startup. **Zero tables are locked, zero policies are dropped, and `public."__EFMigrationsHistory"` + Guardian `search_path` hardenings remain intact.**
3. **Post-Rollback Forensic & Re-Cutover Loop:**
   - Search Railway structured logs for `RLS ENFORCE VIOLATION`, `RLS AUDIT VIOLATION`, `TenantIsolationViolationException`, or PostgreSQL error code `42501`.
   - Wrap the missing legitimate cross-tenant/pre-auth call site in an audited `IRlsElevationScope.Begin(RlsElevationReason.<Reason>, "<justification>")` (or add the missing `TenantId` propagation), add a regression test under `Category=RlsVerification`, verify on staging/canary (Phase 2), and re-apply Phase 3.

---

## 6. Multi-DB Parity Reference (SQL Server & Oracle Deployments)

For enterprise customer deployments running SQL Server or Oracle instead of Supabase PostgreSQL, the identical `Database__ConnectionString` / `Database__MigrationConnectionString` and `Database__RowLevelSecurity__*` contract applies:

| Capability | PostgreSQL (Supabase / Self-Hosted) | SQL Server (`SqlServer`) | Oracle (`Oracle 19c+`) |
|---|---|---|---|
| **Runtime Principal Posture** | `scripe_app`: `rolsuper = false` AND `rolbypassrls = false` | Non-`sysadmin`, non-`db_owner`, without `ALTER ANY SECURITY POLICY` (`db_datareader` + `db_datawriter` only) | App user without `EXEMPT ACCESS POLICY` (`CREATE SESSION` + module table DML + sequence `SELECT` + `EXECUTE` on `SCRIPE_RLS_PKG` via `PUBLIC SYNONYM`) |
| **Startup Verifier Probe (`RlsRuntimeRoleVerifier`)** | `pg_catalog.pg_roles` (`rolsuper OR rolbypassrls`) | `IS_SRVROLEMEMBER('sysadmin') = 1 OR IS_MEMBER('db_owner') = 1 OR HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY') = 1` | `SESSION_PRIVS` (`PRIVILEGE = 'EXEMPT ACCESS POLICY'`) |
| **Session Context Mechanism (`RlsProviderSqlAdapter`)** | `pg_catalog.set_config('app.*', @val, true)` (transaction-local, Supavisor `:6543` safe) | `sys.sp_set_session_context @key = N'scripe_*', @value = @val, @read_only = 0` | `SCRIPE_RLS_PKG.SET_CONTEXT(:tid_hex, ...)` via `PUBLIC SYNONYM` using ODP.NET mixed-endian `Convert.ToHexString(guid.ToByteArray())` `RAW(16)` |
| **Connection-Pool Hygiene** | Automatic expiry on `COMMIT`/`ROLLBACK` (`is_local = true`) | `RlsDbConnectionInterceptor.ConnectionClosing[Async]` clears all 5 keys to `NULL` (`CancellationToken.None`) | `RlsDbConnectionInterceptor.ConnectionClosing[Async]` invokes `SCRIPE_RLS_PKG.CLEAR_CONTEXT` (`CancellationToken.None`) |
| **Write-Side DB Fencing** | `WITH CHECK` + `FORCE ROW LEVEL SECURITY` | `WITH SCHEMABINDING` TVFs + `AFTER INSERT` / `BEFORE UPDATE` / `AFTER UPDATE` / `BEFORE DELETE` `BLOCK PREDICATE` | `DBMS_RLS.CONTEXT_SENSITIVE` VPD policies (`INSERT,UPDATE,DELETE` / split `INSERT` for `OutboxWriteAppend`, `update_check => TRUE`, inline SQL `SYS_CONTEXT` bypass) |
