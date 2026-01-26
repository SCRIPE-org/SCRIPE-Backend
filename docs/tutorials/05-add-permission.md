# Add a Permission

Permissions are dynamic - they're just strings stored in the database. This tutorial shows how to add and use permissions.

## Permission Format

```
resource.action
```

Examples:

- `invoices.view`
- `invoices.create`
- `invoices.update`
- `invoices.delete`
- `invoices.approve`
- `contracts.export`

## Step 1: Seed Permissions

In `DatabaseSeeder.cs`:

```csharp
private static readonly List<(string Resource, string Action, string Description)> DefaultPermissions =
[
    // Existing permissions...

    // Add your new permissions
    ("invoices", "view", "View invoices"),
    ("invoices", "create", "Create invoices"),
    ("invoices", "update", "Update invoices"),
    ("invoices", "delete", "Delete invoices"),
    ("invoices", "approve", "Approve invoices"),
];
```

## Step 2: Create Permission via API

```http
POST /api/permissions
Authorization: Bearer {token}
Content-Type: application/json

{
  "resource": "invoices",
  "action": "approve",
  "description": "Approve invoices for payment",
  "category": "Invoices"
}
```

## Step 3: Use in Controller

### Single Permission

```csharp
[HttpPost]
[PermissionRequired("invoices.create")]
public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest request)
{
    // ...
}
```

### Multiple Permissions (Any)

```csharp
[HttpGet]
[PermissionRequired("invoices.view")]
[PermissionRequired("invoices.create")]  // Either permission works
public async Task<IActionResult> Get()
{
    // User needs at least one of these permissions
}
```

### Check Programmatically

```csharp
public class InvoiceService
{
    private readonly IPermissionChecker _permissionChecker;

    public InvoiceService(IPermissionChecker permissionChecker)
    {
        _permissionChecker = permissionChecker;
    }

    public async Task<bool> CanApprove()
    {
        return _permissionChecker.HasPermission("invoices.approve");
    }

    public async Task<bool> CanManage()
    {
        return _permissionChecker.HasAnyPermission(
            "invoices.create",
            "invoices.update",
            "invoices.delete"
        );
    }

    public async Task<bool> IsAdmin()
    {
        return _permissionChecker.HasAllPermissions(
            "invoices.view",
            "invoices.create",
            "invoices.update",
            "invoices.delete"
        );
    }
}
```

## Step 4: Assign to Role

```http
POST /api/roles/{roleId}/permissions
Authorization: Bearer {token}
Content-Type: application/json

{
  "permissions": [
    { "permissionId": "encrypted-id-1" },
    { "permissionId": "encrypted-id-2" }
  ]
}
```

## Step 5: Assign Role to Admin

```http
POST /api/admins/{adminId}/roles
Authorization: Bearer {token}
Content-Type: application/json

{
  "roleId": "encrypted-role-id",
  "siteId": null,  // null = global
  "inheritToChildren": true
}
```

## Authorization Hierarchy

```
Admin ──→ AdminRole ──→ Role ──→ RolePermission ──→ Permission
            ↓
          SiteId (optional scope)
```

## Permission Scopes

Permissions can be scoped to sites:

| Scope                     | Meaning                      |
| ------------------------- | ---------------------------- |
| `null` (global)           | Access everywhere            |
| Specific site             | Access only that site        |
| `inheritToChildren: true` | Access site and all children |

## Built-in Attributes

| Attribute                     | Usage                               |
| ----------------------------- | ----------------------------------- |
| `[PermissionRequired("x.y")]` | Requires specific permission        |
| `[AdminOnly]`                 | Requires admin JWT (any permission) |
| `[UserOnly]`                  | Requires user (client) JWT          |
| `[Authenticated]`             | Either admin or user                |

## How Permissions Work

1. **Login**: JWT includes all permissions as claims
2. **Request**: `PermissionAuthorizationHandler` checks claims
3. **Access**: Granted if permission claim exists

```csharp
// In JWT claims
{
  "admin": "true",
  "permission": ["invoices.view", "invoices.create", ...]
}
```

## Best Practices

### ✅ Do

- Use consistent naming: `resource.action`
- Seed essential permissions
- Use descriptive names
- Group by category

### ❌ Don't

- Create overly specific permissions
- Skip permission checks
- Hardcode permissions in code (use seeder)
