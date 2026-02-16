# Specification Pattern

> Reusable, composable, testable query predicates for Entity Framework Core.

## Overview

The Specification Pattern encapsulates query predicates into named, reusable objects, replacing scattered inline lambdas throughout repositories and services.

**Before:**
```csharp
query.Where(e => !e.IsDeleted && e.IsActive)
     .Where(e => e.TenantId == tenantId)
     .Where(e => e.Name.ToLower().Contains(search));
```

**After:**
```csharp
query.Where(new ActiveAndNotDeletedSpec<Entity>())
     .Where(new EntityByTenantSpec(tenantId))
     .Where(new EntitySearchSpec(search));
```

---

## Core Infrastructure

Located in `Core.Domain/Abstractions/`:

```csharp
// The contract
public interface ISpecification<T>
{
    Expression<Func<T, bool>> ToExpression();
    bool IsSatisfiedBy(T entity);
}

// Base class with composition
public abstract class Specification<T> : ISpecification<T>
{
    public abstract Expression<Func<T, bool>> ToExpression();
    public bool IsSatisfiedBy(T entity) => ToExpression().Compile()(entity);
}
```

### Combinators

Specifications can be composed with `And`, `Or`, and `Not`:

```csharp
var spec = new NotDeletedSpec<Admin>()
    .And(new AdminByTenantSpec(tenantId))
    .And(new AdminSearchSpec(search));

query.Where(spec);
```

---

## Using with Repositories

The `Repository<T, TId>` base class includes `.Where()` overloads that accept `ISpecification<T>`:

```csharp
// In any repository method
var query = AsNoTracking()
    .Where(new NotDeletedSpec<Entity>())
    .Where(new EntitySearchSpec(search));
```

For `CountAsync`, use `.ToExpression()`:

```csharp
var count = await CountAsync(new UnreadNotificationSpec(userId).ToExpression(), ct);
```

---

## Available Specifications

### Common Specifications (`Core.Domain/Specifications/CommonSpecifications.cs`)

| Specification | Matches |
|---|---|
| `NotDeletedSpec<T>` | `!e.IsDeleted` |
| `IsDeletedSpec<T>` | `e.IsDeleted` |
| `IsActiveSpec<T>` | `e.IsActive` |
| `ActiveAndNotDeletedSpec<T>` | `!e.IsDeleted && e.IsActive` |
| `ByIdSpec<T>` | `e.Id == id` |
| `ByIdsSpec<T>` | `ids.Contains(e.Id)` |
| `CreatedAfterSpec<T>` | `e.CreatedAt >= date` |
| `CreatedBeforeSpec<T>` | `e.CreatedAt <= date` |
| `CreatedBetweenSpec<T>` | `e.CreatedAt >= from && e.CreatedAt <= to` |

### Identity Specifications

**Admin Specs** (`Identity.Domain/Specifications/AdminSpecifications.cs`):

| Specification | Matches |
|---|---|
| `AdminByTenantSpec(Guid?)` | Admins in given tenant |
| `AdminByTenantScopeSpec(IEnumerable<Guid>)` | Admins in any of given tenants |
| `AdminSearchSpec(string)` | Username, FirstName, LastName, or Email contains search |
| `AdminStatusSpec(bool)` | Active or blocked admins |
| `SystemAdminSpec` | `IsSuperAdmin && TenantId == null` |
| `AdminWithSuperAdminRoleSpec` | Has at least one active super admin role |

**User, Role, Tenant Specs** follow the same pattern.

**Junction Specs** (`Identity.Domain/Specifications/JunctionSpecifications.cs`):

| Specification | Matches |
|---|---|
| `ActiveAdminRoleSpec` | Non-deleted, non-expired admin role |
| `AdminRoleByAdminSpec(Guid)` | Admin roles for a specific admin |
| `AdminRoleByRoleSpec(Guid)` | Admin roles for a specific role |
| `TenantPermissionByTenantSpec(Guid)` | Permissions for a specific tenant |
| `RolePermissionByRoleSpec(Guid)` | Permissions for a specific role |
| `MenuOverrideByUserScopeSpec(Guid, Guid?)` | Menu overrides by admin + tenant |

**Audit & Notification Specs** (`Core.Domain/Specifications/AuditAndNotificationSpecifications.cs`):

| Specification | Matches |
|---|---|
| `AuditByTimestampSpec(DateTime, DateTime)` | Audit logs within time range |
| `AuditByEventTypeSpec(string)` | Audit logs by event type |
| `AuditSearchSpec(string)` | Search across event type, details, IP |
| `AuditByTenantScopeSpec(IEnumerable<Guid>)` | Audit logs scoped to tenants |
| `NotificationByUserSpec(Guid)` | Notifications for a user |
| `UnreadNotificationSpec(Guid)` | Unread notifications for a user |
| `MessageTemplateSearchSpec(string)` | Search templates by name or subject |

---

## Creating New Specifications

### 1. Simple Spec (one parameter)

```csharp
public sealed class ProductByCategory : Specification<Product>
{
    private readonly Guid _categoryId;

    public ProductByCategory(Guid categoryId) => _categoryId = categoryId;

    public override Expression<Func<Product, bool>> ToExpression() =>
        p => p.CategoryId == _categoryId;
}
```

### 2. Parameterless Spec

```csharp
public sealed class FeaturedProductSpec : Specification<Product>
{
    public override Expression<Func<Product, bool>> ToExpression() =>
        p => p.IsFeatured && !p.IsDeleted && p.Stock > 0;
}
```

### 3. Search Spec

```csharp
public sealed class ProductSearchSpec : Specification<Product>
{
    private readonly string _search;

    public ProductSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Product, bool>> ToExpression() =>
        p => p.Name.ToLower().Contains(_search)
             || (p.SKU != null && p.SKU.ToLower().Contains(_search));
}
```

### 4. Navigation Property Spec

```csharp
public sealed class AdminWithSuperAdminRoleSpec : Specification<Admin>
{
    public override Expression<Func<Admin, bool>> ToExpression() =>
        a => a.AdminRoles.Any(ar =>
            !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperAdmin
        );
}
```

---

## When NOT to Use Specifications

Keep inline lambdas when:

1. **In-memory LINQ** — Operating on already-materialized collections (LINQ-to-Objects), not EF queries
2. **Truly one-off predicates** — Used exactly once, no reuse value
3. **Complex hierarchical queries** — `HierarchyPath.StartsWith()` or other SQL-specific string operations tightly coupled to a single method
4. **Entity discovery predicates** — Simple `a => a.Id == id && !a.IsDeleted` in service methods

---

## CLI Integration

The NEXORA CLI automatically generates a search specification when creating modules or features:

- **Module:** `EntitySearchSpec.cs` — Searches by `Name` and `Description`
- **Feature:** `{Entity}SearchSpec.cs` — Searches by the first searchable string property

Generated repositories use `NotDeletedSpec<T>` and the entity's `SearchSpec` by default, ensuring every new entity follows the pattern from day one.

---

## File Locations

```
Core.Domain/
├── Abstractions/
│   └── Specification.cs              # ISpecification<T>, Specification<T>, combinators
└── Specifications/
    ├── CommonSpecifications.cs        # NotDeleted, IsActive, ById, etc.
    └── AuditAndNotificationSpecifications.cs

{Module}.Domain/
└── Specifications/
    ├── EntitySpecifications.cs        # Entity-specific specs
    └── JunctionSpecifications.cs      # Junction table specs
```

---

## Related Docs

- [Architecture](architecture.md) — Overall system architecture
- [Authorization](authorization.md) — Permission and role system
