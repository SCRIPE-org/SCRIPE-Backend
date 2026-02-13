# Permission System

> Seeded permissions, categories, RBAC guards, and field-level security.

---

## Overview

Permissions are the atomic units of the RBAC system. They are **seeded at startup** via database migrations — admins cannot create or delete permissions. Each permission belongs to a category and can be assigned to roles with optional field-level restrictions and data scope.

---

## Architecture

```mermaid
flowchart TB
    subgraph "Seeding"
        Seed[Database Seed] --> DB[(Permissions Table)]
    end
    
    subgraph "Runtime"
        Request[API Request] --> Attr["[PermissionRequired]"]
        Attr --> Cache[PermissionCache]
        Cache --> Check{Has Permission?}
        Check -->|Yes| Handler[Execute Handler]
        Check -->|No| Forbidden[403 Forbidden]
    end
    
    subgraph "Assignment"
        Role[Role] --> RP[RolePermission]
        RP --> Perm[Permission]
        RP --> Fields[RestrictedFields]
        RP --> Scope[Scope: Own/All]
    end
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/permissions` | `permissions.view` | List all permissions |
| `GET` | `/api/permissions/my` | — | My assigned permissions |
| `GET` | `/api/permissions/{id}` | `permissions.view` | Permission by ID |
| `GET` | `/api/permissions/categories` | `permissions.view` | All categories |

---

## Permission Categories

| Category | Permissions |
|----------|------------|
| `admins` | `view`, `create`, `update`, `delete`, `assign_role`, `remove_role`, `impersonate`, `transfer` |
| `roles` | `view`, `create`, `update`, `delete`, `assign_permissions` |
| `permissions` | `view` |
| `tenants` | `view`, `create`, `update`, `delete`, `manage_permissions`, `cascade_delete` |
| `users` | `view`, `create`, `update`, `delete` |
| `menus` | `view`, `create`, `update`, `delete` |
| `audit` | `view`, `export` |
| `recycle_bin` | `view`, `restore` |
| `dashboard` | `view`, `export` |

### Permission Naming Convention

```
{category}.{action}
```

Examples: `admins.create`, `roles.assign_permissions`, `tenants.cascade_delete`

---

## Backend Implementation

### Authorization Flow

1. Request arrives at controller endpoint
2. `[PermissionRequired("admins.create")]` attribute triggers authorization
3. `PermissionAuthorizationHandler` extracts admin ID from JWT
4. Looks up permissions from `IAdminPermissionCache` (Redis/memory)
5. If permission exists → allow. If not → 403 Forbidden.

### Permission Cache

Permissions are cached server-side at login time:

```csharp
public interface IAdminPermissionCache
{
    void PrimeCache(Guid adminId, List<string> roles, 
                    List<string> permissions, 
                    Dictionary<string, List<string>> restrictedFields,
                    Dictionary<string, string> permissionScopes);
    
    bool HasPermission(Guid adminId, string permission);
    List<string> GetRestrictedFields(Guid adminId, string resource);
    string GetScope(Guid adminId, string permission); // "Own" or "All"
}
```

### Field-Level Security

Each `RolePermission` can define restricted fields:

```json
{
    "restrictedFields": ["salary", "ssn", "bankAccount"]
}
```

When an admin views entities, these fields are filtered out of the response based on their role's restrictions.

### Data Scope

Each permission can be scoped:
- **`All`**: Can access all records (subject to tenant scope)
- **`Own`**: Can only access records they created or are assigned to

---

## Frontend Integration

### Permission Hooks

```typescript
// Check single permission
const canCreate = usePermission("admins.create");

// Check multiple permissions
const { canView, canCreate, canDelete } = usePermissions({
    canView: "admins.view",
    canCreate: "admins.create",
    canDelete: "admins.delete",
});
```

### Permission Gate Component

```tsx
<PermissionGate permission="reports.export">
    <ExportButton />  {/* Only rendered if user has permission */}
</PermissionGate>
```

### Permission Viewer Page

The `/settings/permissions` page shows all permissions grouped by category with:
- Permission name and description
- Whether the current admin has each permission
- Search and category filter

---

## Related Features

- [Role Management](role-management.md) — Permissions assigned to roles
- [Admin Management](admin-management.md) — Permission gates for admin actions
- [Tenant Management](tenant-management.md) — Tenant permission pools
- [Menu System](menu-system.md) — Menu items gated by permissions
