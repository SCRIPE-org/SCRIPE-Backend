# Authorization System

> Dynamic RBAC with server-side permission caching, tenant hierarchy, field-level security, and data scoping.

---

## Overview

Template.SCRIPE uses **Dynamic Role-Based Access Control (RBAC)** with tenant hierarchy support. Permissions are **NOT stored in JWT claims** — instead, they are cached server-side in Redis/memory at login time and resolved per-request.

```
Admin ──→ AdminRole ──→ Role ──→ RolePermission ──→ Permission
                                      │
                                 RestrictedFields
                                      │
                                   Scope (Own/All)
```

---

## Permission Architecture

### Server-Side Permission Cache

At login time, the admin's full permission set is computed and cached:

```csharp
IAdminPermissionCache.PrimeCache(
    adminId,
    roles: ["Admin", "Manager"],
    permissions: ["admins.view", "admins.create", ...],
    restrictedFields: { "admins": ["salary", "ssn"] },
    permissionScopes: { "admins.view": "Own" }
);
```

On each request, `PermissionAuthorizationHandler` checks the cache — **not the JWT**.

### JWT Claims (Lean Token)

The JWT is intentionally lean — only identity information:

```json
{
  "sub": "{adminId}",
  "username": "{username}",
  "tenantId": "{tenantId}",
  "hierarchyPath": "/root/tenant-a/",
  "iat": 1234567890,
  "exp": 1234571490
}
```

> **Why not permissions in JWT?** Permissions can change (role updated, permission revoked) and the change takes effect immediately via cache invalidation — no need to wait for token expiry.

---

## Permissions

### Format

```
resource.action
```

### Complete Permission Categories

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

### Seeding Permissions

Permissions are **seeded at startup** via `DatabaseSeeder.cs`:

```csharp
("admins", "create", "Create new administrators"),
("admins", "delete", "Delete administrators"),
("audit", "view", "View audit logs"),
("audit", "export", "Export audit logs"),
```

Permissions **cannot** be created via API — they are code-defined.

---

## Roles

### Creating a Role

```http
POST /api/roles
{
  "name": "Branch Manager",
  "code": "BRANCH_MANAGER",
  "tenantId": "encrypted-tenant-id"
}
```

Roles are **always scoped to a tenant**. System admins (no tenant) can create system-wide roles.

### Assigning Permissions to Role

```http
POST /api/roles/{id}/permissions
{
  "permissions": [
    {
      "permissionId": "encrypted-id",
      "restrictedFields": ["salary", "bankAccount"],
      "scope": "Own"
    }
  ]
}
```

Each permission assignment includes:
- **RestrictedFields**: Which entity fields this role CANNOT see (field-level security)
- **Scope**: `Own` (only own records) or `All` (all records within tenant)

---

## Admin Role Assignment

```http
POST /api/admins/{id}/roles
{
  "roleId": "encrypted-role-id"
}
```

### Sync Roles (Replace All)

```http
PUT /api/admins/{id}/roles/sync
{
  "roleIds": ["role-1-encrypted", "role-2-encrypted"]
}
```

---

## Authorization Attributes

### Require Specific Permission

```csharp
[HttpPost]
[PermissionRequired("contracts.create")]
public async Task<IActionResult> Create() { }
```

### Require Admin Auth Only

```csharp
[HttpGet]
[AdminOnly]
public async Task<IActionResult> GetProfile() { }
```

### Require User (Client) Auth

```csharp
[HttpGet]
[UserOnly]
public async Task<IActionResult> MyOrders() { }
```

### Either Admin or User

```csharp
[HttpGet]
[Authenticated]
public async Task<IActionResult> SharedEndpoint() { }
```

---

## Authorization Flow

```mermaid
sequenceDiagram
    participant Client
    participant Middleware
    participant AuthHandler as PermissionAuthorizationHandler
    participant Cache as IAdminPermissionCache
    participant Controller

    Client->>Middleware: Request + JWT
    Middleware->>Middleware: Validate JWT signature
    Middleware->>AuthHandler: [PermissionRequired("admins.create")]
    AuthHandler->>AuthHandler: Extract adminId from JWT
    AuthHandler->>Cache: HasPermission(adminId, "admins.create")
    Cache-->>AuthHandler: true/false
    alt Has Permission
        AuthHandler-->>Controller: Execute handler
    else Missing Permission
        AuthHandler-->>Client: 403 Forbidden
    end
```

---

## Programmatic Permission Checking

```csharp
public class MyService
{
    private readonly IPermissionChecker _checker;

    public bool CanApprove()
    {
        return _checker.HasPermission("contracts.approve");
    }

    public bool CanManage()
    {
        return _checker.HasAnyPermission(
            "contracts.create",
            "contracts.update"
        );
    }
}
```

---

## Field-Level Security

When a role has restricted fields for a permission:

```json
{
  "restrictedFields": ["salary", "ssn", "bankAccount"]
}
```

The `FieldProjectionMiddleware` automatically strips these fields from API responses before they reach the client.

---

## Data Scope

| Scope | Access |
|-------|--------|
| `All` | All records within the admin's tenant hierarchy |
| `Own` | Only records created by or assigned to the admin |

---

## Tenant Hierarchy Scoping

```
HQ (level 0)
├── Region A (level 1)
│   ├── Branch 1 (level 2)
│   └── Branch 2 (level 2)
└── Region B (level 1)
```

Admin assigned to "Region A" can access:
- Region A data
- Branch 1 data
- Branch 2 data

Scoping uses the `HierarchyPath` materialized path pattern for efficient queries.

---

## Related Docs

- [Permission System](features/permission-system.md) — Full permission reference
- [Role Management](features/role-management.md) — Role CRUD and assignment
- [Tenant Management](features/tenant-management.md) — Tenant hierarchy
