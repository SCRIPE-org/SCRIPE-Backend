# Template.CQRS

> **.NET 8 Clean Architecture Template** with CQRS, DDD, and Dynamic RBAC Permission System

## 🏗️ Architecture

```
src/
├── Core/                           # Shared Kernel
│   ├── Core.Domain/               # Base entities, interfaces, domain events
│   ├── Core.Application/          # CQRS abstractions, Result pattern, behaviors
│   └── Core.Infrastructure/       # Generic repository, UoW, interceptors
│
└── Modules/
    └── Identity/                  # Authentication & Authorization Module
        ├── Identity.Domain/       # User, Admin, Role, Permission, Site entities
        ├── Identity.Application/  # DTOs, Mapping, Commands, Queries
        └── Identity.Infrastructure/ # Repositories, DbContext, EF configurations
```

## ✨ Features

### Core Framework

- **CQRS Pattern** with MediatR
- **Result Pattern** for error handling (no exceptions for expected failures)
- **Pure Data Entities** following Single Responsibility Principle
- **Domain Events** infrastructure
- **Audit Trail** automatic via EF Interceptors
- **Soft Delete** support on all entities
- **ID Encryption** for secure API responses

### Identity Module

- **Multi-tenant Site Hierarchy** (materialized path for efficient tree queries)
- **Dynamic RBAC** with Resource.Action permissions
- **Role-Permission Scoping** (all, own_site, own_site_children, own)
- **Field-level Restrictions** per role-permission
- **JWT Authentication** with refresh tokens
- **Social Auth** ready (Google, Facebook, Apple)
- **Admin & User** management

### DTOs Structure

Each entity has separate DTOs:

- `Create*Request` - POST operations
- `Update*Request` - PUT operations
- `*Response` - GET operations
- `*ListResponse` - GET list operations

## 🚀 Getting Started

### Prerequisites

- .NET 8 SDK
- SQL Server (or update connection string for your DB)

### Configuration

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=TemplateCQRS;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "IdEncryption": {
    "Key": "your-32-character-secret-key-here!"
  }
}
```

### Registration in Program.cs

```csharp
builder.Services.AddCoreApplication(typeof(Identity.Application.DependencyInjection));
builder.Services.AddCoreInfrastructure(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
```

## 📁 Project Structure

| Project                   | Description                                               |
| ------------------------- | --------------------------------------------------------- |
| `Core.Domain`             | Base entity classes, repository interfaces, domain events |
| `Core.Application`        | MediatR abstractions, behaviors, Result pattern           |
| `Core.Infrastructure`     | Generic repository, UnitOfWork, EF interceptors           |
| `Identity.Domain`         | User, Admin, Role, Permission, Site entities              |
| `Identity.Application`    | DTOs (Create/Update/Response), AutoMapper profiles        |
| `Identity.Infrastructure` | IdentityDbContext, repositories, EF configurations        |

## 🔐 Permission System

### Permission Format

```
resource.action (e.g., users.view, contracts.approve)
```

### Scope Levels

| Scope               | Description                        |
| ------------------- | ---------------------------------- |
| `all`               | Access all records                 |
| `own_site`          | Access records in user's site only |
| `own_site_children` | Access site and all child sites    |
| `own`               | Access only own records            |

## 🛠️ Best Practices

- **SOLID Principles** - Pure data entities, ISP for repositories
- **Clean Architecture** - Dependencies flow inward
- **CQRS** - Separate read/write models
- **Repository Pattern** with Unit of Work
- **Domain Events** for decoupled modules
- **ID Encryption** for API security

## 📝 License

MIT License
