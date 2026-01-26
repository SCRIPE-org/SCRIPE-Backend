# Template.CQRS

> **.NET 8 Modular Monolith Template** with CQRS, DDD, and Dynamic RBAC

## 🏗️ Architecture

```
src/
├── Core/                    # Shared Kernel
│   ├── Core.Domain/        # Base entities, interfaces
│   ├── Core.Application/   # CQRS, Result pattern, Authorization
│   └── Core.Infrastructure/# Repository, UoW, ID encryption
├── Modules/
│   └── Identity/           # Authentication & Authorization
│       ├── Identity.Domain/
│       ├── Identity.Application/
│       └── Identity.Infrastructure/
└── Host/
    └── API/                # Entry point
```

## ✨ Key Features

- **CQRS** with MediatR + FluentValidation
- **Result Pattern** for error handling
- **ID Encryption** (AES) for API security
- **Dynamic RBAC** with `[PermissionRequired("resource.action")]`
- **Multi-tenant** Site hierarchy
- **JWT Auth** with role/permission claims

## 🔐 Dynamic Permission System

### How It Works

1. **Admins create permissions** via API (e.g., `contracts.approve`)
2. **Permissions assigned to roles** with scope overrides
3. **Roles assigned to admins** for specific sites
4. **JWT includes all permissions** as claims
5. **`DynamicPermissionPolicyProvider`** creates policies automatically
6. **Endpoints protected** with `[PermissionRequired("x.y")]`

### Authorization Attributes

| Attribute                     | Description                        |
| ----------------------------- | ---------------------------------- |
| `[AdminOnly]`                 | Only authenticated admins          |
| `[UserOnly]`                  | Only authenticated users (clients) |
| `[Authenticated]`             | Both admins and users              |
| `[PermissionRequired("x.y")]` | Admin with specific permission     |

### Permission Scopes

| Scope               | Access Level     |
| ------------------- | ---------------- |
| `all`               | All records      |
| `own_site`          | User's site only |
| `own_site_children` | Site + children  |
| `own`               | Own records only |

## 🚀 Getting Started

```bash
# Build
dotnet build Template.CQRS.sln

# Run
dotnet run --project src/Host/API/API.csproj
```

### Configuration

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=TemplateCQRS;Trusted_Connection=True"
  },
  "IdEncryption": {
    "Key": "your-32-char-secret-key!!"
  },
  "Jwt": {
    "Secret": "your-jwt-secret-min-32-chars",
    "Issuer": "TemplateCQRS",
    "Audience": "TemplateCQRS"
  }
}
```

## 📝 API Endpoints

| Endpoint                      | Method | Permission                 |
| ----------------------------- | ------ | -------------------------- |
| `/api/auth/admin/login`       | POST   | Anonymous                  |
| `/api/auth/refresh`           | POST   | Anonymous                  |
| `/api/auth/me`                | GET    | Authenticated              |
| `/api/admins`                 | GET    | `admins.view`              |
| `/api/admins/{id}`            | GET    | `admins.view`              |
| `/api/admins`                 | POST   | `admins.create`            |
| `/api/permissions`            | POST   | `permissions.create`       |
| `/api/roles`                  | POST   | `roles.create`             |
| `/api/roles/{id}/permissions` | POST   | `roles.manage_permissions` |

## 🛠️ Best Practices

- **SOLID** - Pure data entities, ISP repositories
- **Clean Architecture** - Dependencies flow inward
- **CQRS** - Separate read/write models
- **DDD** - Aggregate roots, domain events
