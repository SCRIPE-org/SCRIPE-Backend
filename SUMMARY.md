# Template.CQRS - Complete Summary

> .NET 8 | CQRS | DDD | Dynamic RBAC | Multi-Database | Modular Monolith

---

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default Admin**: `superadmin` / `Admin@123`  
**Swagger**: `https://localhost:5001`

---

## 🗄️ Database Configuration

Change `appsettings.json` only - no code changes:

| Provider   | Config                     |
| ---------- | -------------------------- |
| SQL Server | `"Provider": "SqlServer"`  |
| Oracle     | `"Provider": "Oracle"`     |
| PostgreSQL | `"Provider": "PostgreSql"` |

All type conversions (bool, Guid, DateTime) handled automatically.

---

## 🏗️ Architecture

```
src/
├── Core/                     # Shared kernel
│   ├── Core.Domain/         # Entities, interfaces
│   ├── Core.Application/    # CQRS, behaviors, auth
│   └── Core.Infrastructure/ # Database, services
├── Modules/
│   └── Identity/            # Auth module
│       ├── Domain/
│       ├── Application/
│       └── Infrastructure/
└── Host/API/                # Entry point
```

---

## ⚡ Key Features

| Feature             | Description                                   |
| ------------------- | --------------------------------------------- |
| **CQRS**            | Commands (write) / Queries (read) via MediatR |
| **Dynamic RBAC**    | Create permissions at runtime                 |
| **Tenant Scoping**  | Multi-tenant hierarchy support                |
| **Menu System**     | Dynamic, permission-based navigation          |
| **ID Encryption**   | AES encryption for API security               |
| **Two-Factor Auth** | TOTP 2FA for Admins & Users                   |
| **File Storage**    | Chunked uploads, local/cloud                  |
| **Caching**         | Redis with Memory fallback                    |
| **Background Jobs** | Hangfire Dashboard, Async Workers             |
| **SOLID**           | One class per file                            |
| **Soft Delete**     | Never hard delete                             |
| **Audit Trail**     | CreatedBy, ModifiedBy tracking                |

---

## 🔐 Authorization

```csharp
[AdminOnly]                           // Admin JWT required
[UserOnly]                            // User (client) JWT
[PermissionRequired("admins.create")] // Dynamic permission
```

**Seeded Permissions**: `admins.*`, `roles.*`, `permissions.*`, `tenants.*`, `users.*`, `menus.*`

---

## 📡 API Endpoints

| Endpoint                       | Description       |
| ------------------------------ | ----------------- |
| `POST /api/auth/admin/login`   | Admin login       |
| `POST /api/auth/mfa/verify`    | 2FA Verification  |
| `POST /api/auth/user/register` | User registration |
| `GET /api/menus/my`            | Dynamic Menu      |
| `GET/POST /api/admins`         | Admin CRUD        |
| `GET/POST /api/roles`          | Role management   |
| `GET/POST /api/tenants`        | Tenant hierarchy  |
| `/hangfire`                    | Jobs Dashboard    |
| `/health`                      | Health check      |

---

## 📚 Documentation

| Doc                                                | Content                           |
| -------------------------------------------------- | --------------------------------- |
| [Getting Started](docs/getting-started.md)         | Quick setup guide                 |
| [Database Config](docs/database-configuration.md)  | Multi-DB support                  |
| [Architecture](docs/architecture.md)               | CQRS, DDD patterns                |
| [Technical Reference](docs/TECHNICAL_REFERENCE.md) | **Deep Dive: Security & Tenancy** |
| [Authorization](docs/authorization.md)             | RBAC system                       |

### Tutorials

1. [Add a Module](docs/tutorials/01-add-new-module.md)
2. [Add an Entity](docs/tutorials/02-add-entity.md)
3. [Add a Command](docs/tutorials/03-add-command.md)
4. [Add a Query](docs/tutorials/04-add-query.md)
5. [Add a Permission](docs/tutorials/05-add-permission.md)
6. [Add an API Endpoint](docs/tutorials/06-add-api-endpoint.md)

---

## 🔧 For New Projects

1. Clone template
2. Update `appsettings.json`:
   - `Database.Provider` + `ConnectionString`
   - `Jwt.Secret` (change!)
   - `IdEncryption.Key` (change!)
3. Run: `dotnet run --project src/Host/API`
4. Add your modules in `src/Modules/`

---

## 📊 Project Stats

- **Entities**: Admin, User, Role, Permission, Site, RefreshToken, OtpCode
- **CQRS Handlers**: 15+ Commands, 10+ Queries
- **Principles**: SOLID, DRY, YAGNI
- **Patterns**: Repository, UnitOfWork, CQRS, MediatR Behaviors
