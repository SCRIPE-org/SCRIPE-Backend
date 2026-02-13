# Recycle Bin

> Soft delete pattern, view deleted items, and restore with bulk support.

---

## Overview

All entities in the system use **soft delete** — they are never permanently removed from the database. Instead, `IsDeleted` and `DeletedAt` flags are set. The Recycle Bin module provides an interface to view, restore, and bulk-restore soft-deleted items.

---

## Architecture

```mermaid
flowchart LR
    subgraph "Delete Flow"
        Action[Delete Action] --> Soft[Set IsDeleted=true, DeletedAt=now]
        Soft --> DB[(Database)]
    end
    
    subgraph "Restore Flow"
        Bin[Recycle Bin] --> Restore[Set IsDeleted=false, DeletedAt=null]
        Restore --> DB
    end
    
    subgraph "Query Filter"
        Query[Normal Query] --> Filter["WHERE IsDeleted = false"]
        BinQuery[Recycle Bin Query] --> BinFilter["WHERE IsDeleted = true"]
    end
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/recycle-bin` | `recycle_bin.view` | List deleted items |
| `POST` | `/api/recycle-bin/{type}/{id}/restore` | `recycle_bin.restore` | Restore item |
| `POST` | `/api/recycle-bin/bulk-restore` | `recycle_bin.restore` | Bulk restore |

---

## Backend Implementation

### Soft Delete Base

All entities inherit from `AuditableEntity` which includes:

```csharp
public abstract class AuditableEntity
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}
```

### Global Query Filter

EF Core applies a global query filter to exclude soft-deleted records:

```csharp
builder.HasQueryFilter(e => !e.IsDeleted);
```

The Recycle Bin ignores this filter using `IgnoreQueryFilters()`.

### List Deleted Items

1. Query all entity types with `IgnoreQueryFilters()` where `IsDeleted = true`
2. Return unified list with:
   - Entity type (Admin, Role, Tenant, etc.)
   - Entity name/title
   - Deleted at timestamp
   - Deleted by admin name

### Restore Item

1. Find the entity by type + ID (using `IgnoreQueryFilters()`)
2. Set `IsDeleted = false`, `DeletedAt = null`, `DeletedBy = null`
3. Audit log the restoration

### Bulk Restore

1. Accept a list of `{ type, id }` pairs
2. Restore each item in a transaction
3. Audit log each restoration

### Supported Entity Types

| Entity | Restorable |
|--------|-----------|
| Admin | ✅ |
| User | ✅ |
| Role | ✅ |
| Tenant | ✅ |
| MenuItem | ✅ |

---

## Frontend Integration

### Module Structure

```
modules/system/recycle-bin/
├── src/
│   ├── data/repositories/      # RecycleBinRepository
│   └── presentation/
│       ├── viewmodels/
│       │   └── useRecycleBinViewModel.ts
│       ├── views/
│       │   └── RecycleBinView.tsx
│       └── components/
│           └── RecycleBinTable.tsx
```

### View Features

- Unified table showing all deleted items across entity types
- Filter by entity type
- Restore button per item
- Bulk restore with selection
- Confirmation dialog before restore

---

## Related Features

- [Admin Management](admin-management.md) — Deleted admins appear in recycle bin
- [Role Management](role-management.md) — Deleted roles appear in recycle bin
- [Tenant Management](tenant-management.md) — Cascade-deleted tenants appear in recycle bin
