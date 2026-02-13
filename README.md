# Template.CQRS

> **.NET 10 Modular Monolith** — CQRS, DDD, Dynamic RBAC, Multi-Database Support

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default login**: `superadmin` / `P@ssw0rd`

📚 **[Technical Reference & Architecture](docs/TECHNICAL_REFERENCE.md)** | [Full Documentation](docs/README.md)

---

## 🛡️ Security Highlights

- **Rate Limiting & DDoS Protection**
- **Global Exception Handling (No Leaks)**
- **Strict File Upload Security**
- **Optimistic Concurrency (RowVersion)**
- **Encrypted IDs & Field-Level Security**

---

## 🗄️ Database Configuration

**Just change `appsettings.json` — no code changes needed!**

### SQL Server (Default)

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=.;Database=TemplateCQRS;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### Oracle

```json
{
  "Database": {
    "Provider": "Oracle",
    "ConnectionString": "Data Source=//localhost:1521/XE;User Id=CQRS;Password=cqrs;"
  }
}
```

### PostgreSQL

```json
{
  "Database": {
    "Provider": "PostgreSql",
    "ConnectionString": "Host=localhost;Database=templatecqrs;Username=postgres;Password=postgres"
  }
}
```

| Feature  | SQL Server         | Oracle      | PostgreSQL  |
| -------- | ------------------ | ----------- | ----------- |
| Bool     | `bit`              | `NUMBER(1)` | `boolean`   |
| Guid     | `uniqueidentifier` | `RAW(16)`   | `uuid`      |
| DateTime | `datetime2`        | `TIMESTAMP` | `timestamp` |
| Naming   | PascalCase         | UPPERCASE   | snake_case  |

---

## 🏗️ Architecture

```
src/
├── Core/                      # Shared Kernel
│   ├── Core.Domain/          # Base entities, interfaces
│   ├── Core.Application/     # CQRS, behaviors, authorization
│   └── Core.Infrastructure/  # Database, services
├── Modules/
│   └── Identity/             # Authentication module
└── Host/API/                 # Entry point
```

---

## ✨ Features

| Feature             | Description                       |
| ------------------- | --------------------------------- |
| **Multi-Database**  | SQL Server, Oracle, PostgreSQL    |
| **Dynamic RBAC**    | Create permissions at runtime     |
| **Tenant Scoping**  | Multi-tenant hierarchy support    |
| **Menu System**     | Dynamic, permission-based menus   |
| **CQRS**            | Commands/Queries via MediatR      |
| **ID Encryption**   | AES encryption for API security   |
| **Two-Factor Auth** | TOTP 2FA for Admins & Users       |
| **Bulk Actions**    | Efficient CRUD for large datasets |
| **File Storage**    | Chunked uploads, local/cloud      |
| **Caching**         | Redis with Memory fallback        |
| **Background Jobs** | Hangfire Dashboard, Async Jobs    |
| **Health Checks**   | `/health`, `/health/ready`        |
| **SOLID**           | One class per file                |

---

## 📚 Documentation

- [Getting Started](docs/getting-started.md)
- [Database Configuration](docs/database-configuration.md)
- [Authorization & Menus](docs/authorization.md)

### Tutorials

1. [Add a New Module](docs/tutorials/01-add-new-module.md)
2. [Add an Entity](docs/tutorials/02-add-entity.md)
3. [Add a Command (CQRS)](docs/tutorials/03-add-command.md)
4. [Add a Query (CQRS)](docs/tutorials/04-add-query.md)
5. [Add a Permission](docs/tutorials/05-add-permission.md)
6. [Add an API Endpoint](docs/tutorials/06-add-api-endpoint.md)

---

## 🔐 Authorization

```csharp
[AdminOnly]                           // Admin auth required
[UserOnly]                            // User (client) auth
[PermissionRequired("admins.create")] // Dynamic permission
```

---

## 📡 API Endpoints

### Auth

- `POST /api/auth/admin/login` - Admin login
- `POST /api/auth/user/login` - User login
- `POST /api/auth/user/register` - User registration
- `POST /api/auth/refresh` - Refresh token
- `POST /api/auth/mfa/setup` - Setup 2FA
- `POST /api/auth/mfa/verify` - Verify 2FA

### Protected

- `GET/POST /api/menus/my` - Dynamic Menu
- `GET/POST /api/admins` - Admin management
- `GET/POST /api/roles` - Role management
- `POST /api/permissions` - Create permissions
- `GET/POST /api/tenants` - Tenant hierarchy

### Utilities

- `POST /api/uploads` - Chunked file upload
- `/hangfire` - Background jobs dashboard
- `/health` - System health

---

## 🎯 For New Projects

1. Clone template
2. Update `appsettings.json`:
   - Set `Database.Provider` and `ConnectionString`
   - Change `Jwt.Secret` and `IdEncryption.Key`
3. Run: `dotnet run --project src/Host/API`
4. Add your modules in `src/Modules/`

---

## 📊 20 Seeded Permissions

`admins.*`, `roles.*`, `permissions.*`, `tenants.*`, `users.*`, `menus.*`
