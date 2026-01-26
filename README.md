# Template.CQRS

> **.NET 8 Modular Monolith** — CQRS, DDD, Dynamic RBAC, Multi-Database Support

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default login**: `superadmin` / `Admin@123`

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
    "ConnectionString": "Data Source=//localhost:1521/XEPDB1;User Id=system;Password=oracle;"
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

### Auto-Detection

```json
{
  "Database": {
    "Provider": "Auto",
    "ConnectionString": "..."
  }
}
```

System auto-detects provider from connection string format.

### How It Works

| Feature  | SQL Server         | Oracle      | PostgreSQL  |
| -------- | ------------------ | ----------- | ----------- |
| Bool     | `bit`              | `NUMBER(1)` | `boolean`   |
| Guid     | `uniqueidentifier` | `RAW(16)`   | `uuid`      |
| DateTime | `datetime2`        | `TIMESTAMP` | `timestamp` |
| Naming   | PascalCase         | UPPERCASE   | snake_case  |

**All handled automatically!**

---

## 🏗️ Architecture

```
src/
├── Core/                    # Shared Kernel
│   ├── Core.Domain/        # Entities, interfaces
│   ├── Core.Application/   # CQRS, Authorization
│   └── Core.Infrastructure/# Database, Services
├── Modules/Identity/        # Auth module
└── Host/API/               # Entry point
```

---

## ✨ Features

| Feature            | Description                    |
| ------------------ | ------------------------------ |
| **Multi-Database** | SQL Server, Oracle, PostgreSQL |
| **Dynamic RBAC**   | Create permissions at runtime  |
| **CQRS**           | Commands/Queries via MediatR   |
| **ID Encryption**  | AES for API security           |
| **Health Checks**  | `/health`, `/health/ready`     |
| **API Versioning** | Ready for v1, v2               |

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

### Protected (requires permissions)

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
