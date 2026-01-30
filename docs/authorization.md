# Authorization System

## Overview

Template.CQRS uses **Dynamic Role-Based Access Control (RBAC)** with tenant hierarchy support.

```
Admin ──→ AdminRole ──→ Role ──→ RolePermission ──→ Permission
            │
         TenantId (optional scope)
```

---

## Permissions

### Format

```
resource.action
```

### Examples

| Permission          | Description            |
| ------------------- | ---------------------- |
| `admins.view`       | View admin list        |
| `admins.create`     | Create new admins      |
| `admins.update`     | Update admins          |
| `roles.assign`      | Assign roles to admins |
| `menus.view`        | View menu items        |

### Creating Permissions

**Via Seeder (DatabaseSeeder.cs)**:

```csharp
("admins", "create", "Create new administrators")
```

**Via API**:

```http
POST /api/permissions
{ "resource": "contracts", "action": "approve" }
```

---

## Roles

### Creating a Role

```http
POST /api/roles
{
  "name": "Branch Manager",
  "code": "BRANCH_MANAGER",
  "tenantId": null  // null = global results
}
```

### Assigning Permissions to Role

```http
POST /api/roles/{id}/permissions
{
  "permissions": [
    { "permissionId": "encrypted-id" }
  ]
}
```

---

## Admin Role Assignment

```http
POST /api/admins/{id}/roles
{
  "roleId": "encrypted-id",
  "tenantId": "encrypted-tenant-id",  // null = global
  "inheritToChildren": true
}
```

### Scopes

| Scope          | Access                |
| -------------- | --------------------- |
| No tenant      | Global (all tenants)  |
| Specific tenant| Only that tenant      |
| Tenant+inherit | Tenant and all children|

---

## Using in Controllers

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

## How It Works

1. **Login**: Admin/User gets JWT with permissions as claims
2. **Request**: `PermissionAuthorizationHandler` checks claims
3. **Granted**: If permission exists in claims

### JWT Claims

```json
{
  "sub": "admin-id",
  "admin": "true",
  "tenant": "tenant-id",
  "permission": ["admins.view", "admins.create", ...]
}
```

---

## Tenant Hierarchy

```
HQ (level 0)
├── Region A (level 1)
│   ├── Branch 1 (level 2)
│   └── Branch 2 (level 2)
└── Region B (level 1)
```

Admin assigned to "Region A" with `inheritToChildren: true` can access:

- Region A
- Branch 1
- Branch 2

---

## Default Seeded Permissions

| Category    | Permissions                  |
| ----------- | ---------------------------- |
| Admins      | view, create, update, delete |
| Roles       | view, create, update, delete |
| Permissions | view, create                 |
| Tenants     | view, create, update, delete |
| Users       | view, create, update, delete |
| Menus       | view, create, update, delete |
