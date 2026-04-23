# Architecture Overview

## Modular Monolith

```
┌────────────────────────────────────────────────────────────────┐
│                          Host (API)                             │
│   Controllers, Program.cs, Swagger, Health Checks               │
│   Middleware: GlobalException, RequestLogging, RateLimit         │
├────────────────────────────────────────────────────────────────┤
│                          Modules                                │
│  ┌──────────────────────┐  ┌──────────────────────┐            │
│  │     Identity         │  │    [Your Module]     │            │
│  │  ├─ Application      │  │  ├─ Application      │            │
│  │  ├─ Domain           │  │  ├─ Domain           │            │
│  │  └─ Infrastructure   │  │  └─ Infrastructure   │            │
│  └──────────────────────┘  └──────────────────────┘            │
├────────────────────────────────────────────────────────────────┤
│                      Core (Shared Kernel)                       │
│  ┌─────────────────┐ ┌─────────────────┐ ┌─────────────────┐   │
│  │ Core.Application│ │ Core.Domain     │ │Core.Infra       │   │
│  │ - NEXORA          │ │ - Entity        │ │ - Repository    │   │
│  │ - Behaviors     │ │ - Interfaces    │ │ - UnitOfWork    │   │
│  │ - Authorization │ │ - Primitives    │ │ - DbContext     │   │
│  │ - Caching       │ │ - Result<T>     │ │ - Audit         │   │
│  └─────────────────┘ └─────────────────┘ └─────────────────┘   │
└────────────────────────────────────────────────────────────────┘
```

## Dependency Flow

```
Host → Module.Infrastructure → Module.Application → Module.Domain
                 ↓                      ↓                  ↓
          Core.Infrastructure → Core.Application → Core.Domain
```

**Rule**: Dependencies only flow inward. Domain never depends on Infrastructure.

---

## NEXORA Pattern

### Commands (Write Operations)

```
Controller → MediatR → [Pipeline Behaviors] → CommandHandler → Repository → Database
                              │
                    ┌─────────┼──────────────────────┐
                    │         │                      │
               Validation  Feature Check      Webhook Dispatch
```

```csharp
// Command: What to do
public record CreateAdminCommand(string Username, string Email) : ICommand<string>;

// Handler: How to do it
public class CreateAdminCommandHandler : ICommandHandler<CreateAdminCommand, string>
{
    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // 1. Validate business rules
        // 2. Create entity
        // 3. Persist via repository
        // 4. Return encrypted ID
    }
}

// Validator: Input validation
public class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand> { }
```

### Queries (Read Operations)

```
Controller → MediatR → QueryHandler → Repository → Database
```

```csharp
public record GetAdminByIdQuery(string Id) : IQuery<AdminResponse>;

public class GetAdminByIdQueryHandler : IQueryHandler<GetAdminByIdQuery, AdminResponse> { }
```

### MediatR Pipeline Behaviors

All commands/queries pass through these behaviors in order:

| Order | Behavior | Purpose |
|-------|----------|---------|
| 1 | `LoggingBehavior` | Logs entry/exit, timing, errors |
| 2 | `CachingBehavior` | Caches `ICacheable` queries and invalidates on commands |
| 3 | `ValidationBehavior` | Runs FluentValidation |
| 4 | `FeatureCheckBehavior` | Edition/feature gating before handler execution |
| 5 | `WebhookDispatchBehavior` | Dispatches webhook events after handler execution |
| 6 | Handler | Actual business logic |

---

## Result Pattern

Never throw exceptions for expected failures. Use `Result<T>`:

```csharp
public async Task<Result<string>> Handle(...)
{
    if (invalid)
        return Error.Validation("Invalid input");

    if (notFound)
        return Error.NotFound("Not found");

    if (duplicate)
        return Error.Conflict("Already exists");

    return encryptedId; // Success
}
```

---

## Entity Hierarchy

```
IEntity<TId>
    ↓
Entity<TId> (+ ISoftDeletable)
    ↓
AuditableEntity<TId> (+ IAuditable: CreatedBy, ModifiedBy, CreatedAt, ModifiedAt)
    ↓
AggregateRoot<TId> (+ Domain Events)
```

All entities get:
- **Soft Delete**: `IsDeleted`, `DeletedAt`, `DeletedBy` — global query filter auto-excludes
- **Auditing**: `CreatedBy`, `ModifiedBy`, `CreatedAt`, `ModifiedAt` — auto-set by interceptor

---

## Repository Pattern

```csharp
// Interface Segregation
IReadRepository<T, TId>  // GetById, Find, Exists
IWriteRepository<T, TId> // Add, Update, Delete
IRepository<T, TId>      // Both + Queryable
```

---

## Specification Pattern

Query predicates encapsulated as reusable, composable, testable objects:

```csharp
// Instead of scattered inline lambdas:
query.Where(e => !e.IsDeleted);
query.Where(e => e.Name.ToLower().Contains(search));

// Use named specifications:
query.Where(new NotDeletedSpec<Entity>());
query.Where(new EntitySearchSpec(search));
```

Key specs: `NotDeletedSpec<T>`, `ActiveAndNotDeletedSpec<T>`, `ByIdSpec<T>`, plus entity-specific search and filter specs.

See [Specification Pattern](specification-pattern.md) for full reference.

---

## Authorization Model

Permissions are **cached server-side** at login (not in JWT):

```
Admin → AdminRole → Role → RolePermission → Permission
                                │
                           RestrictedFields (field-level security)
                                │
                             Scope (Own/All)
```

See [Authorization](authorization.md) for full details.

---

## Audit Pipeline

Four sources feed into `IAuditService`:

| Source | What It Captures |
|--------|-----------------|
| MediatR handlers + manual audit calls | Security/business audit events |
| `AuditableEntityInterceptor` | Entity create/update/delete diffs |
| `IAuditService` (manual) | Login attempts, security events |
| `RequestLoggingMiddleware` | Every HTTP request |

See [Audit Logging](features/audit-logging.md) for full details.

---

## Key Concepts

| Concept | Location | Purpose |
|---------|----------|---------|
| Domain Events | `AggregateRoot` | Cross-aggregate communication |
| Tenant Hierarchy | `Tenant.HierarchyPath` | Multi-tenant with parent/child tenants |
| Audit Trail | `IAuditable` + `IAuditService` | Full change tracking |
| ID Encryption | `IIdEncryptionService` | Hide internal IDs from API (AES-256) |
| Permissions | `PermissionRequired` + cache | Dynamic RBAC via server-side cache |
| Permission Cache | `IAdminPermissionCache` | Redis/memory cache per admin |
| Field-Level Security | `RolePermission.RestrictedFields` | Strip sensitive fields from responses |
| Data Scope | `RolePermission.Scope` | Own vs All record access |
| Multi-Database | `DatabaseOptions` | SQL Server, Oracle, PostgreSQL |
| Rate Limiting | Middleware | IP-based, per-endpoint policies |

---

## Related Docs

- [Specification Pattern](specification-pattern.md) — Reusable query specifications
- [Authorization](authorization.md) — Full RBAC details
- [Getting Started](getting-started.md) — Setup guide
- [Database Configuration](database-configuration.md) — Multi-DB setup
- [Technical Reference](TECHNICAL_REFERENCE.md) — Deep security & infra details
