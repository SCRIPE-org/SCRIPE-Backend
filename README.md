# Template.CQRS

> **.NET 8 Modular Monolith Template** — CQRS, DDD, Dynamic RBAC, Microservices-Ready

## 🏗️ Architecture

```
src/
├── Core/                      # Shared Kernel
│   ├── Core.Domain/          # Base entities, interfaces, domain events
│   ├── Core.Application/     # CQRS, Result pattern, Authorization
│   └── Core.Infrastructure/  # Repository, UoW, ID encryption
├── Modules/
│   └── Identity/             # Authentication & Authorization
│       ├── Identity.Domain/
│       ├── Identity.Application/
│       └── Identity.Infrastructure/
└── Host/
    └── API/                  # Entry point
```

## ✨ Features

| Feature             | Description                                |
| ------------------- | ------------------------------------------ |
| **CQRS**            | Commands/Queries with MediatR              |
| **Result Pattern**  | No exceptions for expected failures        |
| **Dynamic RBAC**    | Admin-created permissions, auto-enforced   |
| **ID Encryption**   | AES encryption for API IDs                 |
| **Multi-tenant**    | Site hierarchy with scoped access          |
| **JWT Auth**        | Roles & permissions as claims              |
| **Health Checks**   | `/health`, `/health/ready`, `/health/live` |
| **API Versioning**  | Ready for breaking changes                 |
| **Database Seeder** | Auto-creates SuperAdmin on startup         |

## 🚀 Quick Start

```bash
# Run
dotnet run --project src/Host/API/API.csproj

# Default login
Username: superadmin
Password: Admin@123
```

### Configuration

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=TemplateCQRS;Trusted_Connection=True"
  },
  "IdEncryption": { "Key": "your-32-char-secret-key!!" },
  "Jwt": {
    "Secret": "your-jwt-secret-min-32-chars",
    "Issuer": "TemplateCQRS",
    "Audience": "TemplateCQRS"
  }
}
```

## 🔐 Authorization System

### Attributes

```csharp
[AdminOnly]                              // Admin auth required
[UserOnly]                               // User (client) auth required
[Authenticated]                          // Any auth
[PermissionRequired("admins.create")]    // Admin + permission
```

### How Dynamic Permissions Work

1. Admin creates permission: `POST /api/permissions` → `{ "resource": "invoices", "action": "approve" }`
2. Creates role: `POST /api/roles` → `{ "name": "Accountant" }`
3. Assigns permission: `POST /api/roles/{id}/permissions`
4. Assigns role to admin: `POST /api/admins/{id}/roles`
5. Admin logs in → JWT includes all permissions
6. Endpoint checks: `[PermissionRequired("invoices.approve")]` ✓

### Scopes

| Scope               | Access           |
| ------------------- | ---------------- |
| `all`               | All records      |
| `own_site`          | User's site only |
| `own_site_children` | Site + children  |
| `own`               | Own records only |

## 📡 API Endpoints

### Auth

| Method | Endpoint                  | Description       |
| ------ | ------------------------- | ----------------- |
| POST   | `/api/auth/admin/login`   | Admin login       |
| POST   | `/api/auth/user/login`    | User login        |
| POST   | `/api/auth/user/register` | User registration |
| POST   | `/api/auth/refresh`       | Refresh token     |
| GET    | `/api/auth/me`            | Current user info |

### Admins (requires `admins.*` permissions)

| Method | Endpoint                          | Permission            |
| ------ | --------------------------------- | --------------------- |
| GET    | `/api/admins`                     | `admins.view`         |
| GET    | `/api/admins/{id}`                | `admins.view`         |
| POST   | `/api/admins`                     | `admins.create`       |
| POST   | `/api/admins/{id}/roles`          | `admins.assign_roles` |
| DELETE | `/api/admins/{id}/roles/{roleId}` | `admins.assign_roles` |

### Roles & Permissions

| Method | Endpoint                      | Permission                 |
| ------ | ----------------------------- | -------------------------- |
| POST   | `/api/roles`                  | `roles.create`             |
| POST   | `/api/roles/{id}/permissions` | `roles.manage_permissions` |
| POST   | `/api/permissions`            | `permissions.create`       |

### Sites

| Method | Endpoint          | Permission     |
| ------ | ----------------- | -------------- |
| GET    | `/api/sites`      | `sites.view`   |
| GET    | `/api/sites/tree` | `sites.view`   |
| POST   | `/api/sites`      | `sites.create` |
| PUT    | `/api/sites/{id}` | `sites.update` |

### Health

| Endpoint        | Purpose            |
| --------------- | ------------------ |
| `/health`       | Full health status |
| `/health/ready` | Readiness probe    |
| `/health/live`  | Liveness probe     |

## 🎯 Microservices-Ready

✅ Modular structure  
✅ Own DbContext per module  
✅ Domain events infrastructure  
✅ No cross-module entity references  
✅ Health checks  
✅ API versioning

To split Identity to microservice:

1. Extract `Identity.Contracts` for shared DTOs
2. Add message bus (RabbitMQ/Azure Service Bus)
3. Replace direct DB with API/gRPC calls

## 📁 Seeded Permissions

On first run, the following are auto-created:

- `admins.view`, `admins.create`, `admins.update`, `admins.delete`, `admins.assign_roles`
- `roles.view`, `roles.create`, `roles.update`, `roles.delete`, `roles.manage_permissions`
- `permissions.view`, `permissions.create`
- `sites.view`, `sites.create`, `sites.update`, `sites.delete`
- `users.view`, `users.create`, `users.update`, `users.delete`
