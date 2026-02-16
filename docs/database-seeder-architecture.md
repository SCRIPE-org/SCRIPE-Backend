# 10.3 Database Seeder Architecture

> Smart, idempotent, self-healing database seeding with modular file organization.

---

## Architecture

```mermaid
graph TB
    subgraph "Orchestrator"
        DS[DatabaseSeeder<br/>~65 lines, IHostedService]
    end

    subgraph "Seeding Modules (Persistence/Seeding/)"
        GT[GuardianTriggerSeeder<br/>CREATE OR REPLACE]
        PS[PermissionSeeder<br/>⭐ Smart Sync]
        RA[RoleAndAdminSeeder<br/>⭐ Self-Healing]
        MI[MenuItemSeeder<br/>Seed Once]
        MT[MessageTemplateSeeder<br/>Seed Once]
    end

    DS -->|1. Always| GT
    DS -->|2. Smart| PS
    DS -->|3. Smart| RA
    DS -->|4. If Empty| MI
    DS -->|5. If Empty| MT
    PS -->|returns all perms| RA
```

---

## File Structure

```
Identity.Infrastructure/Persistence/
├── DatabaseSeeder.cs                     # Orchestrator (IHostedService, ~65 lines)
└── Seeding/
    ├── GuardianTriggerSeeder.cs          # Oracle triggers (idempotent)
    ├── PermissionSeeder.cs              # ⭐ Smart sync — definitions + upsert
    ├── RoleAndAdminSeeder.cs            # ⭐ Self-healing — roles + admin recovery
    ├── MenuItemSeeder.cs                # Seed-once (menus have CRUD)
    └── MessageTemplateSeeder.cs         # Seed-once (10 templates × 2 languages)
```

---

## Seeding Strategies

### Strategy 1: Smart Sync (Permissions)

Runs on **every startup**. Compares code-defined permissions against the database and takes the appropriate action:

| Scenario | Action |
|---|---|
| New permission in code, missing in DB | **INSERT** — auto-created |
| Permission exists but name/description changed | **UPDATE** — metadata synced |
| Permission deleted from DB | **RE-CREATE** — restored from code definition |
| All permissions match | **NO-OP** — logged at Debug level |

#### Adding a New Permission

Just add a `P(...)` entry to the `Definitions` array in `PermissionSeeder.cs`:

```csharp
// PermissionSeeder.cs — Just add one line:
P("invoices", "view",   "Invoices",  "View",   "View invoices",           "عرض الفواتير",           "Invoices", "الفواتير"),
P("invoices", "create", "Invoices",  "Create", "Create invoices",         "إنشاء الفواتير",         "Invoices", "الفواتير"),
P("invoices", "update", "Invoices",  "Update", "Update invoices",         "تعديل الفواتير",         "Invoices", "الفواتير"),
P("invoices", "delete", "Invoices",  "Delete", "Delete invoices",         "حذف الفواتير",           "Invoices", "الفواتير"),
```

On next startup:
1. `PermissionSeeder` inserts the 4 new permissions
2. `RoleAndAdminSeeder` auto-assigns them to `SYSTEM_SUPER_ADMIN`

**Zero manual SQL. Zero migration. Zero wiring.**

#### Permission Definition Record

```csharp
private record PermissionDef(
    string Resource,      // e.g. "admins"
    string Action,        // e.g. "view"
    string NameEn,        // Display name (English)
    string ActionEn,      // Action display (English)
    string DescEn,        // Description (English)
    string DescAr,        // Description (Arabic)
    string CategoryEn,    // Category (English)
    string CategoryAr     // Category (Arabic)
);
```

The `Code` is auto-generated as `{resource}.{action}` (e.g. `admins.view`).

---

### Strategy 2: Self-Healing (Roles + Admin)

Runs on **every startup**. Ensures critical system entities exist and are correctly configured:

| Entity | Check | Recovery Action |
|---|---|---|
| `SYSTEM_SUPER_ADMIN` role | Exists? | Re-create with all permissions |
| `SYSTEM_DEFAULT` role | Exists? | Re-create with no permissions |
| `superadmin` user | Exists? | Re-create with default password `P@ssw0rd` |
| Super admin ↔ role link | Assigned? | Re-link `superadmin` to `SYSTEM_SUPER_ADMIN` |
| Missing permission assignments | All assigned? | Add new permissions (temporarily unlocks role) |

#### Permission Assignment Flow

```mermaid
flowchart TD
    A[Load SYSTEM_SUPER_ADMIN role<br/>with RolePermissions] --> B{Role exists?}
    B -->|No| C[Re-create role]
    B -->|Yes| D{IsPermissionLocked?}
    C --> D
    D -->|Yes| E[Temporarily unlock]
    D -->|No| F
    E --> F[Compare existingPermIds<br/>vs allPermissions]
    F --> G{Missing any?}
    G -->|Yes| H[Add RolePermission<br/>for each missing]
    G -->|No| I[Re-lock role]
    H --> I
```

---

### Strategy 3: Seed Once (Menus + Templates)

Only seeds if the target table is **completely empty**. This respects admin CRUD operations — if an admin deletes a menu item, it stays deleted.

| Table | Seed Count | When |
|---|---|---|
| `MenuItems` | 16 items (2 groups + 14 children) | Only if empty |
| `MessageTemplates` | 20 records (10 templates × EN + AR) | Only if empty |

---

### Strategy 4: Idempotent (Guardian Triggers)

Oracle `CREATE OR REPLACE` SQL triggers that protect critical rows at the database level:

| Trigger | Protects |
|---|---|
| `trg_guard_superadmin_role` | Prevents DELETE/deactivation of `SYSTEM_SUPER_ADMIN` role |
| `trg_guard_superadmin_user` | Prevents DELETE/deactivation of `superadmin` user |
| `trg_guard_default_role` | Prevents DELETE of `SYSTEM_DEFAULT` role |
| `trg_guard_system_permissions` | Prevents DELETE of system permissions |

---

## Orchestrator Execution Order

```csharp
// DatabaseSeeder.cs — StartAsync()
await context.Database.MigrateAsync(ct);

// 1. Guardian triggers (always — CREATE OR REPLACE)
await GuardianTriggerSeeder.EnsureAsync(context, logger, ct);

// 2. Permissions — smart sync (returns List<Permission> for step 3)
var allPermissions = await PermissionSeeder.SyncAsync(context, logger, ct);

// 3. Roles + Admin — smart recovery (uses allPermissions)
await RoleAndAdminSeeder.SyncAsync(context, passwordHasher, allPermissions, logger, ct);

// 4. Menu Items — seed once
await MenuItemSeeder.SeedIfEmptyAsync(context, logger, ct);

// 5. Message Templates — seed once
await MessageTemplateSeeder.SeedIfEmptyAsync(context, logger, ct);
```

> **Order matters**: Step 2 must run before step 3 because `RoleAndAdminSeeder` needs the full list of permissions to assign to the super admin role.

---

## DI Registration

```csharp
// Identity.Infrastructure/DependencyInjection.cs
services.AddHostedService<DatabaseSeeder>();
```

The orchestrator is registered as an `IHostedService` — it runs once on application startup before HTTP traffic is accepted.

---

## Logging

| Level | When |
|---|---|
| `Information` | Permissions inserted/updated/re-created, roles recreated, admin recreated |
| `Warning` | Critical entity was missing and had to be recovered |
| `Debug` | No-op operations (everything up to date) |

Example startup logs:

```
[INF] Starting database seeding...
[INF] Permission sync: 2 inserted, 0 updated, 0 deleted. Total: 42
[INF] Assigned 2 new permission(s) to SYSTEM_SUPER_ADMIN role
[DBG] Role and admin sync complete
[DBG] Menu items already seeded — skipping
[DBG] Message templates already seeded — skipping
[INF] Database seeding complete
```
