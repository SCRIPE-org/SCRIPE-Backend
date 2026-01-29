# Template.CQRS

> **.NET 8 Modular Monolith** — CQRS, DDD, Dynamic RBAC, Multi-Database Support

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default login**: `superadmin` / `Admin@123`

📚 **[Full Documentation](docs/README.md)**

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

| Feature            | Description                     |
| ------------------ | ------------------------------- |
| **Multi-Database** | SQL Server, Oracle, PostgreSQL  |
| **Dynamic RBAC**   | Create permissions at runtime   |
| **CQRS**           | Commands/Queries via MediatR    |
| **ID Encryption**  | AES encryption for API security |
| **File Storage**   | Chunked uploads, local/cloud    |
| **Caching**        | Redis with Memory fallback      |
| **Background Jobs**| Email queue, async workers      |
| **Health Checks**  | `/health`, `/health/ready`      |
| **SOLID**          | One class per file              |

---

## 📚 Documentation

- [Getting Started](docs/getting-started.md)
- [Database Configuration](docs/database-configuration.md)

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

### Protected

- `GET/POST /api/admins` - Admin management
- `GET/POST /api/roles` - Role management
- `POST /api/permissions` - Create permissions
- `GET/POST /api/sites` - Site hierarchy

### Health

- `/health` - Full status
- `/health/ready` - Readiness probe
- `/health/live` - Liveness probe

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

`admins.*`, `roles.*`, `permissions.*`, `sites.*`, `users.*`
