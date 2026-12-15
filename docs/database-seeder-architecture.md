# 10.3 Database Seeder Architecture

> Two-tier, fail-closed, idempotent database seeding across all 19 SCRIPE backend modules.

---

## Architecture Overview

SCRIPE strictly separates **Tier 1 Production Baseline Seeding** from **Tier 2 Opt-In Development UAT Seeding**:

| Tier | Contract | Master Orchestrator | Scope & Intent |
|---|---|---|---|
| **Tier 1 — Production Baseline** | `IModuleSeeder` (18 modules + Identity Host = 19) | `DatabaseSeeder` (`IHostedService`, sole seeding hosted service) | Migrations, Guardian DDL triggers, permissions, roles, SEC-10 SuperAdmin bootstrap, menus, features, editions, compliance rules, ISO catalogs, and tenant settings backfill |
| **Tier 2 — Development UAT** | `IModuleDevDataSeeder` (17 active `Scoped` modules; `Marketplace` & `Plugins` business-deferred) | `DevDataSeederRunner` (`Singleton`, creating an isolated `IServiceScope` per run) | Deterministic multi-tenant UAT datasets (`DevSeedConstants` UUID v4), demo personas, sample pipelines, bookings, and transactions |

### Execution Flow

```mermaid
graph TB
    Entry["Program.cs"] --> SchemaInit["InitializeDatabaseSchemasAsync()"]
    SchemaInit --> CliCheck{"CLI --seed mode?\n(SeedingExtensions.ExecuteCliSeedModeAsync)"}
    CliCheck -->|Yes| GuardProdFlags["SeedingEnvironmentGuard.EnsureNoForbiddenFlagsInProduction()"]
    CliCheck -->|No (Kestrel Boot)| Hosted["DatabaseSeeder (sole IHostedService)"]
    Hosted --> GuardProdFlags

    GuardProdFlags --> EnabledCheck{"SeedDatabase:Enabled == true\nor CLI --seed?"}
    EnabledCheck -->|No| Skip["Skip seeding cleanly"]
    EnabledCheck -->|Yes| Scope["using SeedingScope.Begin() (AsyncLocal suppresses Outbox & Audit)"]

    Scope --> IdentityCore["Identity Core Baseline\n(MigrateAsync, GuardianTriggers, Permissions, SEC-10 Admin, Workspaces, Menus, Themes, Presets)"]
    IdentityCore --> ModuleLoop["18 IModuleSeeder sorted by (Order, ModuleName)\n[filtered if --seed-module is set]"]
    ModuleLoop --> DevGate{"--seed-dev or\nSeedDatabase:SeedDevData == true?"}
    DevGate -->|No| Done["Complete (Exit 0 / Start Kestrel)"]
    DevGate -->|Yes| DevGuard["SeedingEnvironmentGuard.EnsureDevSeedingAllowed()\nAllowlist: Development, Local, UAT, Testing"]
    DevGuard --> DevRunner["DevDataSeederRunner (17 active Scoped IModuleDevDataSeeder, Order 10..170)"]
    DevRunner --> Done
```

---

## Production Safety & Fail-Closed Guarantees

1. **Fail-Closed Environment Guard (`SeedingEnvironmentGuard`):**
   - Evaluates `IHostEnvironment.EnvironmentName` **plus** `ASPNETCORE_ENVIRONMENT`, `DOTNET_ENVIRONMENT`, and `ENVIRONMENT` process variables.
   - Any environment equal to `Production` or `Prod` (or outside the explicit allowlist `Development`, `Local`, `UAT`, `Testing`) **immediately throws `InvalidOperationException`** before any dev seeding or forbidden CLI flag (`--seed-dev`, `--seed-reset`) executes.
   - Configuration overrides (`SeedDatabase:SeedDevData = true`) **cannot bypass** Production protection.
2. **SEC-10 SuperAdmin Bootstrap (`RoleAndAdminSeeder`):**
   - In `Development`, `RoleAndAdminSeeder` seeds `superadmin` using `SeedDatabase:SuperAdminInitialPassword` (falling back to local dev default only in `Development`).
   - In non-Development environments, missing `SeedDatabase:SuperAdminInitialPassword` fails closed (`InvalidOperationException`). Existing administrator password hashes and custom admin users are always preserved.
3. **Single Seeding `IHostedService`:**
   - `DatabaseSeeder` is the **only** seeding `IHostedService` in the host container. Individual modules (`Entitlements`, `Compliance`, `Communication`, `Plugins`, etc.) register `IModuleSeeder` only and are orchestrated sequentially by `DatabaseSeeder`.
   - When `SeedDatabase:Enabled` is `false` on web boot, `DatabaseSeeder` exits immediately before running `MigrateAsync()` or any module seeder.
   - **Mandatory Pre-Migrated Upgrade Step:** When deploying with `SeedDatabase:Enabled=false` (least-privilege runtime containers that rely on external migrations), upgrades MUST execute `scripe db seed -m Identity` (or `dotnet API.dll --seed --seed-module=Identity` from a privileged migration/deployment job that holds DDL/trigger rights for `GuardianTriggerSeeder`, backfill, and role-pool writes) before routing traffic so `IdentityTenantBackfillSeeder` backfills missing `RowVersion` concurrency tokens and normalizes built-in `LoginTheme` records, and `RoleAndAdminSeeder` reconciles commercial security-policy permissions.
4. **Zero Swallowed Failures & Non-Zero CLI Exit Codes:**
   - Migration (`MigrateAsync`) and module seeder exceptions propagate to `DatabaseSeeder` and `SeedingExtensions.ExecuteCliSeedModeAsync`.
   - On any failure in CLI `--seed` mode, `ExecuteCliSeedModeAsync` logs the critical failure, sets `Environment.ExitCode = 1`, disposes the host cleanly, and aborts startup before Kestrel listens.
   - `OperationCanceledException` is always propagated cleanly.

---

## File Structure

```text
src/Core/Core.Infrastructure/Architecture/
├── IModuleSeeder.cs                  # Tier 1 contract: ModuleName, Order, SeedAsync(...)
├── IModuleDevDataSeeder.cs           # Tier 2 contract: ModuleName, Order, SeedDevAsync(...)
├── SeedingEnvironmentGuard.cs        # Fail-closed Production guard & allowlist
└── DevDataSeederRunner.cs            # Deterministic (Order, ModuleName) dev DAG runner

src/Modules/Identity/Identity.Infrastructure/Persistence/
├── DatabaseSeeder.cs                 # Sole IHostedService & ExecuteAsync(args, ct) entry
├── DatabaseSeeder.Orchestration.cs   # Module targeting, exception propagation & dev gating
└── Seeding/
    ├── GuardianTriggerSeeder.cs      # Cross-DB protective triggers
    ├── PermissionSeeder.cs           # Smart-sync provider upsert
    ├── RoleAndAdminSeeder*.cs        # Self-healing roles + SEC-10 SuperAdmin bootstrap
    ├── WorkspaceSeeder.cs            # Workspace smart sync
    ├── MenuItemSeeder.cs             # Navigation smart sync
    ├── LoginThemeSeeder.cs           # Seed-once login themes
    └── DashboardPresetSeeder.cs      # Seed-once dashboard presets
```

---

## Production Seeding Strategies & Scalability

### 1. Four Baseline Strategies
| Strategy | Examples | Repeat-Run Behavior |
|---|---|---|
| **Smart Sync (Upsert)** | `PermissionSeeder`, `WorkspaceSeeder`, `MenuItemSeeder`, `MessageTemplateSeeder`, `PlatformOptionSetSeeder`, `Compliance` seeders | Inserts missing code-defined items and updates metadata while preserving user/admin `IsSystem = false` customizations |
| **Self-Healing + SEC-10** | `RoleAndAdminSeeder`, `EnsureTenantDomainsAsync`, `CrmPipelineSeeder`, `CrmSettingsSeeder` | Restores `SYSTEM_SUPER_ADMIN`, `SYSTEM_DEFAULT`, and tenant routing metadata without overwriting custom passwords or tenant settings |
| **DDL Guardian Triggers** | `GuardianTriggerSeeder` | Ensures idempotent triggers protecting core system roles and `superadmin` |
| **Seed-Once** | `LoginThemeSeeder`, `DashboardPresetSeeder`, `EditionSeeder`, `FeatureSeeder`, `Marketplace` catalog (when active) | Inserts baseline records only when missing so administrator deletions and edits remain intact |

### 2. Paginated Tenant Backfill (> 1,000 Tenants)
Modules that backfill per-tenant baseline data (`CRMModuleSeeder`, `CustomFieldsModuleSeeder`) paginate through all tenants via `ITenantInfoResolver.GetPagedAsync(page, pageSize: 200, ct)` (deterministically ordered by `HierarchyLevel`, `Name`, `Id`) and clear EF Core's change tracker (`context.ChangeTracker.Clear()`) after each batch. Cryptographic and batch failures propagate immediately without silently skipping remaining tenants.

### 3. Deferred Modules
`Marketplace` and `Plugins` retain `MigrateAsync()` execution in their `IModuleSeeder` so schema tables stay synchronized, while catalog seeding in `MarketplaceModuleSeeder` only activates when `IModulePermissionProvider` is registered for `"Marketplace"`. Their `IModuleDevDataSeeder` registrations remain commented out until those modules leave deferred status.

---

## Ordering & DI Lifetimes

- **Production (`IModuleSeeder`):** Registered as `Scoped` or `Singleton` (each creates its own `IServiceScope` when accessing `DbContext`). Executed in deterministic `(Order, ModuleName)` order:
  - `Identity` (Host core) → `Entitlements` (`10`) → `Compliance` (`20`) → `Plugins` (`30`, schema-only) → remaining 15 modules (`100`, ordered alphabetically by `ModuleName`).
- **Development (`IModuleDevDataSeeder`):** All 17 active implementations are registered consistently as **`Scoped`** and execute in unique `(Order, ModuleName)` DAG order (`Identity = 10` → `Entitlements = 20` → ... → `CatalogPricing = 80`, `CRM = 85` → ... → `Integrations = 160`).

---

## CLI Commands (`scripe-cli`)

| Command | Backend Args | Behavior |
|---|---|---|
| `scripe db seed` | `--seed` | Runs migrations + all 19 production baseline seeders |
| `scripe db seed -m <Mod>` | `--seed --seed-module <Mod>` | Runs migrations + baseline seeding for `<Mod>` only (`Identity` core runs first when targeting `Identity` or when needed; unknown modules fail fast) |
| `scripe db seed --dev` | `--seed --seed-dev` | Runs baseline + `DevDataSeederRunner` (blocked in `Production`) |
| `scripe db seed --dev -m <Mod>` | `--seed --seed-dev --seed-module <Mod>` | Runs baseline + dev seeder for `<Mod>` only (blocked in `Production`) |
| `scripe db reseed -m <Mod> --confirm` | Rolls back / resets migrations + `--seed [--seed-dev]` | Safe destructive reset+reseed workflow (blocked in `Production`, requires `-m`/`--all` and `--confirm`) |
| `scripe db generate-seed <Mod> <Entity>` | N/A | Scaffolds an `IModuleDevDataSeeder` in `Persistence/Seeding/` and auto-wires `AddScoped<IModuleDevDataSeeder, ...>()` in `{Mod}.Infrastructure/DependencyInjection.cs` |
