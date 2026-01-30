# Architecture Overview

## Modular Monolith

```
┌────────────────────────────────────────────────────────────────┐
│                          Host (API)                             │
│   Controllers, Program.cs, Swagger, Health Checks               │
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
│  │ - CQRS          │ │ - Entity        │ │ - Repository    │   │
│  │ - Behaviors     │ │ - Interfaces    │ │ - UnitOfWork    │   │
│  │ - Authorization │ │ - Primitives    │ │ - DbContext     │   │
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

## CQRS Pattern

### Commands (Write Operations)

```
Controller → MediatR → CommandHandler → Repository → Database
                ↓
           Validator (FluentValidation)
```

```csharp
// Command: What to do
public record CreateAdminCommand(string Username, string Email) : ICommand<string>;

// Handler: How to do it
public class CreateAdminCommandHandler : ICommandHandler<CreateAdminCommand, string>
{
    public async Task<Result<string>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // 1. Validate
        // 2. Create entity
        // 3. Persist
        // 4. Return result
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
AuditableEntity<TId> (+ IAuditable)
    ↓
AggregateRoot<TId> (+ Domain Events)
```

---

## Repository Pattern

```csharp
// Interface Segregation
IReadRepository<T, TId>  // GetById, Find, Exists
IWriteRepository<T, TId> // Add, Update, Delete
IRepository<T, TId>      // Both + Queryable
```

---

## Key Concepts

| Concept       | Location               | Purpose                            |
| ------------- | ---------------------- | ---------------------------------- |
| Domain Events | `AggregateRoot`        | Cross-aggregate communication      |
| Tenant Hierarchy | `ITenantRepository`    | Multi-tenant with parent/child tenants |
| Audit Trail   | `IAuditable`           | Track CreatedBy, ModifiedBy        |
| ID Encryption | `IIdEncryptionService` | Hide internal IDs from API         |
| Permissions   | `PermissionRequired`   | Dynamic RBAC                       |
