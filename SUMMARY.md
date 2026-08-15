# Template.SCRIPE — Complete Summary

> .NET 10 · SCRIPE · DDD · Dynamic RBAC · Multi-Tenant Hierarchy · Multi-Database

---

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default Admin**: `superadmin` / `P@ssw0rd`  
**Swagger UI**: `https://localhost:5035`

---

## 🏗️ Architecture

```
src/
├── Core/                          # Shared Kernel
│   ├── Core.Domain/              # Base entities, value objects, interfaces
│   ├── Core.Application/        # SCRIPE pipeline, behaviors, authorization
│   └── Core.Infrastructure/     # Database providers, services, middleware
├── Modules/
│   └── Identity/                 # Identity & Access Management Module
│       ├── Identity.Domain/     # 15 domain entities
│       ├── Identity.Application/# 54+ Commands, 33+ Queries, 87 Handlers
│       └── Identity.Infrastructure/
└── Host/
    └── API/                      # 13 Controllers, middleware pipeline
```

---

## ⚡ Key Features

| Category | Features |
|----------|----------|
| **SCRIPE** | Commands (write) / Queries (read) via AstraFlow pipeline |
| **Dynamic RBAC** | Runtime permissions, categories, field-level security |
| **Multi-Tenant** | Hierarchical tenants with settings, permission pools, cascade delete |
| **Two-Factor Auth** | TOTP, QR code, backup codes, replay prevention |
| **Menu System** | Dynamic, permission-based navigation with drag-drop reorder & overrides |
| **Session Management** | Active sessions list, revoke individual or all sessions |
| **ID Encryption** | AES encryption for all entity IDs in API transit |
| **Audit Trail** | Full change tracking with old/new value diffs, export (CSV/Excel/PDF) |
| **Dashboard** | KPIs, login activity charts, security events, top blocked IPs |
| **File Storage** | Chunked uploads, resumable downloads, ETag caching |
| **Multi-Database** | SQL Server, Oracle, PostgreSQL — config-only switch |
| **Caching** | Redis with in-memory fallback |
| **Background Jobs** | Multi-Provider (Native, Hangfire, Quartz.NET) switchable via config |
| **Soft Delete** | All entities soft-deleted, restorable via Recycle Bin |
| **User Auth** | Registration, email/phone OTP verify, external providers, password reset |

---

## 🗄️ Database Configuration

Change `appsettings.json` only — no code changes:

| Provider | Config |
|----------|--------|
| SQL Server | `"Provider": "SqlServer"` |
| Oracle | `"Provider": "Oracle"` |
| PostgreSQL | `"Provider": "PostgreSql"` |

All type conversions (bool, Guid, DateTime, naming) handled automatically per provider.

---

## 🔐 Authorization

```csharp
[AdminOnly]                           // Admin JWT required
[UserOnly]                            // User (client) JWT
[PermissionRequired("admins.create")] // Dynamic permission check
```

**Permission Categories**: `admins.*` · `roles.*` · `permissions.*` · `tenants.*` · `users.*` · `menus.*` · `audit.*` · `recycle_bin.*` · `dashboard.*`

---

## 📡 API Controllers

| Controller | Endpoints | Description |
|-----------|-----------|-------------|
| `AdminAuthController` | 17 | Login, refresh, logout, profile, avatar, sessions, 2FA, security log |
| `AdminsController` | 19 | CRUD, bulk ops, roles, impersonation, transfer, protection |
| `RolesController` | 12 | CRUD, permissions, clone, tenant-scoped |
| `TenantsController` | 18 | CRUD, hierarchy, settings, permissions, logo, stats |
| `MenusController` | 10 | CRUD, reorder, visibility, overrides |
| `PermissionsController` | 4 | List, my permissions, categories (read-only) |
| `DashboardController` | 9 | KPIs, charts, security events, exports |
| `AuditController` | 3 | Logs, detail, export |
| `RecycleBinController` | 3 | List, restore, bulk restore |
| `UserAuthController` | 15 | Login, register, verify, 2FA, password reset |
| `UsersController` | 5 | CRUD, bulk ops |
| `DownloadsController` | 3 | Download, sessions, resumable |
| `UploadsController` | 1 | Chunked upload |

---

## 📚 Documentation

| Doc | Content |
|-----|---------|
| [Getting Started](docs/getting-started.md) | Quick setup guide |
| [Database Config](docs/database-configuration.md) | Multi-DB support |
| [Architecture](docs/architecture.md) | SCRIPE, DDD patterns |
| [Technical Reference](docs/TECHNICAL_REFERENCE.md) | Deep dive: security, tenancy, pipeline |
| [Authorization](docs/authorization.md) | RBAC system |
| [Feature Docs](docs/features/) | Per-feature deep dives (14 docs) |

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
   - `Jwt.Secret` (**change!**)
   - `IdEncryption.Key` (**change!**)
3. Run: `dotnet run --project src/Host/API`
4. Add your modules in `src/Modules/`

---

## 📊 Project Stats

| Metric | Count |
|--------|-------|
| **Domain Entities** | 15 (Admin, User, Role, Permission, Tenant, MenuItem, TenantSettings, RefreshToken, OtpCode, AdminRole, RolePermission, TenantPermission, RoleMenuItem, MenuOverrideScope, TenantMenuOverride) |
| **Command Handlers** | 54+ |
| **Query Handlers** | 33+ |
| **API Controllers** | 13 |
| **Total Endpoints** | 400+ |
| **Permission Categories** | 9 |
| **Supported Databases** | 3 |
| **Architecture Patterns** | SCRIPE, DDD, Repository, UnitOfWork, Result Pattern, AstraFlow Pipeline Behaviors |
