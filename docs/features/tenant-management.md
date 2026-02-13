# Tenant Management

> Hierarchical multi-tenant system with settings, permission pools, logo upload, and cascade operations.

---

## Overview

Tenants represent organizations in a hierarchical tree structure. Each tenant has its own settings, a pool of available permissions (subset of all system permissions), and can have child tenants. Admins are scoped to their tenant — they can only see data within their tenant hierarchy.

---

## Architecture

```mermaid
graph TB
    Root[Root Tenant]
    Root --> A[Tenant A]
    Root --> B[Tenant B]
    A --> A1[Tenant A.1]
    A --> A2[Tenant A.2]
    B --> B1[Tenant B.1]
    
    style Root fill:#4f46e5,color:#fff
    style A fill:#7c3aed,color:#fff
    style B fill:#7c3aed,color:#fff
    style A1 fill:#a78bfa,color:#fff
    style A2 fill:#a78bfa,color:#fff
    style B1 fill:#a78bfa,color:#fff
```

### Hierarchy Path

Each tenant stores a `HierarchyPath` for efficient hierarchy queries:

```
Root:           /root-id/
Tenant A:       /root-id/tenant-a-id/
Tenant A.1:     /root-id/tenant-a-id/tenant-a1-id/
```

This allows queries like "get all descendants" using `LIKE '/root-id/%'`.

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/tenants` | `tenants.view` | List tenants (paginated) |
| `GET` | `/api/tenants/hierarchy` | `tenants.view` | Full hierarchy tree |
| `GET` | `/api/tenants/my` | — | My tenant info |
| `GET` | `/api/tenants/my/children` | `tenants.view` | My direct children |
| `GET` | `/api/tenants/my/tree` | `tenants.view` | My tenant + all descendants |
| `GET` | `/api/tenants/{id}` | `tenants.view` | Get tenant by ID |
| `GET` | `/api/tenants/{id}/children` | `tenants.view` | Tenant's children |
| `GET` | `/api/tenants/{id}/stats` | `tenants.view` | Tenant statistics |
| `GET` | `/api/tenants/{id}/settings` | `tenants.view` | Tenant settings |
| `GET` | `/api/tenants/{id}/permissions` | `tenants.view` | Available permissions for tenant |
| `GET` | `/api/tenants/{id}/roles` | `tenants.view` | Roles in tenant |
| `GET` | `/api/tenants/{id}/admins` | `tenants.view` | Admins in tenant |
| `POST` | `/api/tenants` | `tenants.create` | Create tenant |
| `PUT` | `/api/tenants/{id}` | `tenants.update` | Update tenant |
| `DELETE` | `/api/tenants/{id}` | `tenants.delete` | Delete tenant |
| `PUT` | `/api/tenants/{id}/settings` | `tenants.update` | Update settings |
| `PUT` | `/api/tenants/{id}/permissions` | `tenants.manage_permissions` | Update permission pool |
| `POST` | `/api/tenants/{id}/logo` | `tenants.update` | Upload tenant logo |

---

## Backend Implementation

### Create Tenant

1. Validate name uniqueness within parent
2. Compute `HierarchyPath` from parent
3. Create `Tenant` entity
4. Create default `TenantSettings`
5. Auto-create a default "Admin" role for the tenant
6. Copy permissions from parent's pool (or all if root-level)
7. Persist + audit log

### TenantSettings

Each tenant has configurable settings:

| Setting | Type | Description |
|---------|------|-------------|
| `Theme` | string | UI theme name |
| `PrimaryColor` | string | Hex color for branding |
| `LogoUrl` | string | Tenant logo path |
| `MaxAdmins` | int | Max number of admins allowed |
| `MaxUsers` | int | Max number of users allowed |
| `AllowSelfRegistration` | bool | Whether users can self-register |
| `DefaultLanguage` | string | `ar` or `en` |
| `SessionTimeout` | int | Minutes before session expires |

### Permission Pools

A tenant's permission pool is a **subset** of the parent's permissions:
- Root tenant has ALL permissions
- Child tenants can only have permissions their parent has
- When assigning roles in a tenant, only permissions from the pool are available
- Removing a permission from the pool cascades: removes it from all roles in the tenant and its children

### Cascade Delete

When deleting a tenant:
- All child tenants are also deleted (cascade)
- All admins in the tenant are soft-deleted
- All roles in the tenant are soft-deleted
- Requires `tenants.cascade_delete` permission

### Tenant Stats

| Stat | Description |
|------|-------------|
| `AdminCount` | Number of admins in this tenant |
| `UserCount` | Number of users |
| `RoleCount` | Number of roles |
| `ChildTenantCount` | Number of direct children |
| `PermissionCount` | Size of permission pool |

---

## Frontend Integration

### Module Structure

```
modules/system/tenants/
├── src/
│   ├── domain/entities/        # Tenant, TenantSettings entities
│   ├── data/repositories/      # TenantRepository
│   └── presentation/
│       ├── viewmodels/
│       │   ├── useTenantListViewModel.ts       # List
│       │   └── useTenantDetailViewModel.ts     # Detail + settings
│       ├── views/
│       │   ├── TenantListView.tsx
│       │   └── TenantDetailView.tsx
│       └── components/
│           ├── TenantHierarchyTree.tsx
│           ├── TenantSettingsForm.tsx
│           └── TenantPermissionsDialog.tsx
```

---

## Related Features

- [Admin Management](admin-management.md) — Admins scoped to tenants
- [Role Management](role-management.md) — Roles scoped to tenants
- [Permission System](permission-system.md) — Tenant permission pools
- [Menu System](menu-system.md) — Menu overrides per tenant
