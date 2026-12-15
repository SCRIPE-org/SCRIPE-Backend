# Database Migrations Guide

> Complete guide to creating, applying, and managing EF Core migrations across SQL Server, Oracle, and PostgreSQL.

---

## Prerequisites

- .NET EF Core CLI tool installed globally:
  ```bash
  dotnet tool install --global dotnet-ef
  ```
- Or the NuGet package for Visual Studio Package Manager Console:
  ```powershell
  Install-Package Microsoft.EntityFrameworkCore.Tools -Project Identity.Infrastructure
  ```

---

## Option 1: Terminal / CLI (Recommended)

Works with any IDE (VS Code, Rider, Terminal).

### Create a Migration

```bash
dotnet ef migrations add MigrationName \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API
```

### Apply Migrations (Update Database)

```bash
dotnet ef database update \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API
```

### Rollback to a Previous Migration

```bash
dotnet ef database update PreviousMigrationName \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API
```

### Remove Last Migration (If Not Applied)

```bash
dotnet ef migrations remove \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API
```

### Generate SQL Script (For Production)

```bash
dotnet ef migrations script \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API \
  --output migration.sql --idempotent
```

> **Tip**: Always use `--idempotent` for production scripts — it generates `IF NOT EXISTS` checks.

---

## Option 2: Package Manager Console (Visual Studio)

If you prefer the **Package Manager Console** window in Visual Studio:

1. **Set Default Project**: Change dropdown to `src\Modules\Identity\Identity.Infrastructure`
2. **Run Commands**:

```powershell
# Create migration
Add-Migration MigrationName -StartupProject src\Host\API

# Apply migrations
Update-Database -StartupProject src\Host\API

# Rollback
Update-Database PreviousMigrationName -StartupProject src\Host\API

# Generate SQL script
Script-Migration -StartupProject src\Host\API -Output migration.sql -Idempotent
```

### Common Error: `'add-migration' is not recognized`

This happens when `Microsoft.EntityFrameworkCore.Tools` is missing from the project:
```powershell
Install-Package Microsoft.EntityFrameworkCore.Tools -Project Identity.Infrastructure
```

---

## Naming Conventions

| Pattern | Example | Usage |
|---------|---------|-------|
| `InitialCreate` | `20260115143021_InitialCreate` | First migration |
| `Add{Feature}` | `20260118092145_AddTenantSettings` | New table/column |
| `Update{Entity}` | `20260120171533_UpdateAdminAddOtp` | Schema change |
| `Remove{Feature}` | `20260125083412_RemoveObsoleteField` | Cleanup |
| `Fix{Issue}` | `20260128141200_FixMenuOverrideKey` | Bug fix migration |

---

## Multi-Database Provider Considerations

| Issue | SQL Server | Oracle | PostgreSQL |
|-------|-----------|--------|-----------|
| `nvarchar(max)` | ✅ Native | ❌ Use `NCLOB` | ✅ Maps to `text` |
| Identity columns | ✅ `IDENTITY` | ❌ Use sequences | ✅ `GENERATED ALWAYS` |
| Identifier length | 128 chars | 30 chars (12c) / 128 (19c+) | 63 chars |
| Bool type | `bit` | `NUMBER(1)` | `boolean` |
| GUID type | `uniqueidentifier` | `RAW(16)` | `uuid` |

### Oracle-Specific Fix

If you see `ORA-00907: missing right parenthesis`:
```csharp
// In entity configuration
entity.Property(e => e.LargeTextField)
    .HasColumnType("NCLOB"); // Instead of nvarchar(max)
```

---

## Best Practices

1. **One migration per feature** — don't combine unrelated schema changes
2. **Test rollback** — always verify `Down()` method works
3. **Never edit applied migrations** — create a new migration instead
4. **Review generated SQL** — use `migrations script` before applying to production
5. **Test across all providers** — a migration valid for SQL Server may fail on Oracle
6. **Use idempotent scripts** — `--idempotent` flag adds safety checks
7. **Backup before production** — always snapshot the database first

---

## Production Deployment Flow

```mermaid
graph LR
    DEV[Developer creates migration] --> GIT[Push to Git]
    GIT --> CI[CI generates SQL script]
    CI --> DBA[DBA reviews script]
    DBA --> BACKUP[Backup production DB]
    BACKUP --> APPLY[Apply during maintenance window]
    APPLY --> SEED["Run scripe db seed -m Identity (required backfill/normalization)"]
    SEED --> HEALTH[Verify health checks]
```

> **Pre-Migrated Upgrades (`SeedDatabase:Enabled=false`):** Always execute the Identity core seeder (`scripe db seed -m Identity` or `dotnet API.dll --seed --seed-module=Identity` using a credential permitted to run Identity trigger/backfill/role seeding rather than a read/DML-restricted web runtime identity) after applying schema migrations and before shifting traffic so `IdentityTenantBackfillSeeder` backfills missing `TenantSettings`/`Tenant` `RowVersion` tokens and built-in `LoginTheme` JSON invariants.
