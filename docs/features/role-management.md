# Role Management

> CRUD, permission assignment, role cloning with anti-privilege-escalation, and tenant scoping.

---

## Overview

Roles are the cornerstone of the RBAC system. Each role holds a set of permissions, and admins are assigned one or more roles. Roles are **tenant-scoped** — each tenant has its own set of roles with permissions limited to the tenant's available permission pool. Role cloning includes anti-privilege-escalation logic.

---

## Architecture

```mermaid
erDiagram
    ADMIN ||--o{ ADMIN_ROLE : has
    ADMIN_ROLE }o--|| ROLE : references
    ROLE ||--o{ ROLE_PERMISSION : has
    ROLE_PERMISSION }o--|| PERMISSION : references
    ROLE }o--|| TENANT : "belongs to"
    TENANT ||--o{ TENANT_PERMISSION : "pool"
    TENANT_PERMISSION }o--|| PERMISSION : references
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/roles` | `roles.view` | List roles (paginated) |
| `GET` | `/api/roles/my-tenant` | `roles.view` | Roles in my tenant |
| `GET` | `/api/roles/my-tenant/permissions` | `roles.view` | Available permissions for my tenant |
| `GET` | `/api/roles/{id}` | `roles.view` | Get role by ID |
| `GET` | `/api/roles/{id}/admin-count` | `roles.view` | Count of admins with this role |
| `GET` | `/api/roles/{id}/permissions` | `roles.view` | Get role's permissions |
| `POST` | `/api/roles` | `roles.create` | Create role (explicit tenant) |
| `POST` | `/api/roles/my-tenant` | `roles.create` | Create role for my tenant |
| `PUT` | `/api/roles/{id}` | `roles.update` | Update role |
| `DELETE` | `/api/roles/{id}` | `roles.delete` | Delete role |
| `POST` | `/api/roles/{id}/permissions` | `roles.assign_permissions` | Assign permissions |
| `DELETE` | `/api/roles/{id}/permissions/{permId}` | `roles.assign_permissions` | Remove permission |
| `POST` | `/api/roles/{id}/clone` | `roles.create` | Clone role |

---

## Backend Implementation

### Tenant Scoping

- **System admins** (no tenant): Can manage roles across all tenants
- **Tenant admins**: Can only manage roles within their own tenant
- When creating roles for a tenant: only permissions from the tenant's **permission pool** are available

### Permission Assignment

Each `RolePermission` record includes:

| Field | Description |
|-------|-------------|
| `RoleId` | The role |
| `PermissionId` | The permission |
| `RestrictedFields` | JSON: which entity fields this permission restricts (field-level security) |
| `Scope` | `Own` or `All` — data scope for this permission |

### Role Cloning (Anti-Privilege-Escalation)

When cloning a role:
1. Create a new role with the same name + " (Copy)"
2. Copy permissions — but **only permissions the cloner also has**
3. Prevents a tenant admin from creating a role more powerful than their own

```csharp
// Only include permissions the cloner actually has
var clonerPermissions = await GetClonerPermissions(clonerId);
var clonedPermissions = sourcePermissions
    .Where(p => clonerPermissions.Contains(p.PermissionId));
```

### Admin Count (Delete Warning)

Before deleting a role, the frontend calls `GET /roles/{id}/admin-count` to show a warning:
> "This role is assigned to 5 admins. Deleting it will remove their permissions."

---

## Frontend Integration

### Module Structure

```
modules/system/roles/
├── src/
│   ├── domain/entities/        # Role, RolePermission entities
│   ├── data/repositories/      # RoleRepository
│   └── presentation/
│       ├── viewmodels/
│       │   ├── useRoleListViewModel.ts       # List page
│       │   └── useRoleDetailViewModel.ts     # Detail page
│       ├── views/
│       │   ├── RoleListView.tsx              # List with CRUD
│       │   └── RoleDetailView.tsx            # Detail + permissions
│       └── components/
│           └── RolePermissionsDialog.tsx     # Permission assignment UI
```

### Role Detail Page

The role detail page (`/roles/{id}`) shows:
- Role info (name, description, tenant, admin count)
- Permissions grouped by category with checkboxes
- Field-level restriction configuration per permission
- Scope selector (Own/All) per permission

---

## Related Features

- [Admin Management](admin-management.md) — Roles assigned to admins
- [Permission System](permission-system.md) — Permissions assigned to roles
- [Tenant Management](tenant-management.md) — Roles scoped to tenants
