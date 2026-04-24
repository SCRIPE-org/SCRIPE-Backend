# NEXORA

> **.NET 10 Modular Monolith** — NEXORA · DDD · Dynamic RBAC · Multi-Tenant · Multi-Database

## 🚀 Quick Start

```bash
dotnet run --project src/Host/API/API.csproj
```

**Default login**: `superadmin` / `Admin@123`  
**Swagger UI**: `https://localhost:5001`

📚 **[Full Documentation Hub](docs/README.md)** · [Technical Reference](docs/TECHNICAL_REFERENCE.md) · [Summary](SUMMARY.md)

---

## 🏗️ Architecture

```
src/
├── Core/                          # Shared Kernel
│   ├── Core.Domain/              # Base entities, value objects, interfaces
│   ├── Core.Application/        # NEXORA pipeline, behaviors, authorization
│   └── Core.Infrastructure/     # Database providers, services, middleware
├── Modules/
│   └── Identity/                 # Identity & Access Management Module
│       ├── Identity.Domain/     #   Entities: Admin, User, Role, Tenant, Menu...
│       ├── Identity.Application/#   44 Commands, 33 Queries, 87 Handlers
│       └── Identity.Infrastructure/ # EF Core, repositories, services
└── Host/
    └── API/                      # Entry point — 13 Controllers, middleware
```

### Key Patterns

| Pattern | Implementation |
|---------|---------------|
| **NEXORA** | Commands (write) / Queries (read) via MediatR |
| **DDD** | Incrementally enriched aggregates + domain events + repository pattern |
| **Result Pattern** | No exceptions for flow control — `Result<T>` everywhere |
| **Mediator Pipeline** | Logging → Caching → Validation → Feature Check → Webhook Dispatch → Handler |
| **Soft Delete** | All entities use `IsDeleted` + `DeletedAt` — never hard delete |
| **Optimistic Concurrency** | `RowVersion` on all auditable entities |

---

## ✨ Feature Overview

| Category | Features |
|----------|----------|
| **Authentication** | Admin & User login, JWT + Refresh tokens, session management, logout |
| **Two-Factor Auth** | TOTP (Google Authenticator), QR code setup, backup codes, replay prevention |
| **Admin Management** | Full CRUD, bulk operations, role assignment, impersonation, transfer, protection flag |
| **Role Management** | CRUD, permission assignment, clone role (anti-privilege-escalation), tenant-scoped |
| **Permission System** | Seeded at startup, categories, dynamic RBAC, attribute-based guards |
| **Tenant Management** | Hierarchical tenants, settings, permission pools, logo upload, stats, cascade delete |
| **Menu System** | Dynamic navigation, permission-based, drag-drop reorder, user/tenant overrides |
| **Dashboard** | KPIs, login activity charts, event distribution, security events, top blocked IPs |
| **Audit Trail** | Full audit pipeline, entity change tracking, search/filter, export (CSV/Excel/PDF) |
| **Recycle Bin** | View soft-deleted items, restore, bulk restore |
| **File Management** | Chunked uploads, resumable downloads, download sessions, ETag caching |
| **User Auth** | Registration, email/phone OTP verify, password reset, external providers (Google/Facebook/Apple/Microsoft) |
| **Multi-Database** | SQL Server, Oracle, PostgreSQL — just change config |
| **Caching** | Redis with in-memory fallback |
| **Background Jobs** | Multi-Provider (Native, Hangfire, Quartz.NET) switchable via config |
| **Security** | Rate limiting, DDoS protection, encrypted IDs, field-level security, strict file validation |

---

## 🗄️ Database Configuration

**Just change `appsettings.json` — no code changes needed:**

### SQL Server (Default)

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=.;Database=TemplateNEXORA;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### Oracle

```json
{
  "Database": {
    "Provider": "Oracle",
    "ConnectionString": "Data Source=//localhost:1521/XE;User Id=NEXORA;Password=NEXORA;"
  }
}
```

### PostgreSQL

```json
{
  "Database": {
    "Provider": "PostgreSql",
    "ConnectionString": "Host=localhost;Database=templateNEXORA;Username=postgres;Password=postgres"
  }
}
```

| Feature | SQL Server | Oracle | PostgreSQL |
|---------|------------|--------|------------|
| Bool | `bit` | `NUMBER(1)` | `boolean` |
| Guid | `uniqueidentifier` | `RAW(16)` | `uuid` |
| DateTime | `datetime2` | `TIMESTAMP` | `timestamp` |
| Naming | PascalCase | UPPERCASE | snake_case |

---

## 🔐 Authorization System

```csharp
[AdminOnly]                           // Admin JWT required
[UserOnly]                            // User (client) JWT required
[PermissionRequired("admins.create")] // Dynamic permission check
```

### Permission Categories

`admins.*` · `roles.*` · `permissions.*` · `tenants.*` · `users.*` · `menus.*` · `audit.*` · `recycle_bin.*` · `dashboard.*`

---

## 📡 API Endpoints

### Authentication (`/api/auth/admin`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/login` | ❌ | Admin login |
| `POST` | `/refresh` | ❌ | Refresh access token |
| `POST` | `/logout` | ✅ | Logout (revoke refresh token) |
| `GET` | `/me` | ✅ | Get current admin profile |
| `PUT` | `/me` | ✅ | Update own profile |
| `POST` | `/me/avatar` | ✅ | Upload avatar |
| `DELETE` | `/me/avatar` | ✅ | Remove avatar |
| `GET` | `/sessions` | ✅ | List active sessions |
| `DELETE` | `/sessions/{id}` | ✅ | Revoke specific session |
| `DELETE` | `/sessions` | ✅ | Revoke all other sessions |
| `GET` | `/security-log` | ✅ | Security activity log |

### Two-Factor Authentication (`/api/auth/admin/2fa`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/enable` | ✅ | Enable 2FA (returns QR code + backup codes) |
| `POST` | `/confirm` | ✅ | Confirm 2FA setup |
| `POST` | `/verify` | ❌ | Verify 2FA during login |
| `POST` | `/disable` | ✅ | Disable 2FA (requires password + OTP/backup code) |
| `POST` | `/backup-codes/regenerate` | ✅ | Regenerate backup codes |

### Admin Management (`/api/admins`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `admins.view` | List admins (paginated) |
| `GET` | `/{id}` | ✅ | `admins.view` | Get admin by ID |
| `POST` | `/` | ✅ | `admins.create` | Create admin |
| `PUT` | `/{id}` | ✅ | `admins.update` | Update admin |
| `DELETE` | `/{id}` | ✅ | `admins.delete` | Soft-delete admin |
| `POST` | `/{id}/roles` | ✅ | `admins.assign_role` | Assign role |
| `DELETE` | `/{id}/roles/{roleId}` | ✅ | `admins.remove_role` | Remove role |
| `PUT` | `/{id}/roles/sync` | ✅ | `admins.assign_role` | Sync all roles |
| `POST` | `/{id}/activate` | ✅ | `admins.update` | Activate/deactivate |
| `POST` | `/{id}/impersonate` | ✅ | `admins.impersonate` | Impersonate admin |
| `POST` | `/{id}/transfer` | ✅ | `admins.transfer` | Transfer to another tenant |
| `POST` | `/bulk/activate` | ✅ | `admins.update` | Bulk activate |
| `POST` | `/bulk/deactivate` | ✅ | `admins.update` | Bulk deactivate |
| `POST` | `/bulk/delete` | ✅ | `admins.delete` | Bulk delete |

### Role Management (`/api/roles`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `roles.view` | List roles |
| `GET` | `/{id}` | ✅ | `roles.view` | Get role |
| `POST` | `/` | ✅ | `roles.create` | Create role |
| `PUT` | `/{id}` | ✅ | `roles.update` | Update role |
| `DELETE` | `/{id}` | ✅ | `roles.delete` | Delete role |
| `GET` | `/{id}/permissions` | ✅ | `roles.view` | Get role permissions |
| `POST` | `/{id}/permissions` | ✅ | `roles.assign_permissions` | Assign permissions |
| `POST` | `/{id}/clone` | ✅ | `roles.create` | Clone role (anti-escalation) |

### Tenant Management (`/api/tenants`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `tenants.view` | List tenants |
| `GET` | `/hierarchy` | ✅ | `tenants.view` | Tenant hierarchy tree |
| `GET` | `/{id}` | ✅ | `tenants.view` | Get tenant |
| `POST` | `/` | ✅ | `tenants.create` | Create tenant (auto-creates roles) |
| `PUT` | `/{id}` | ✅ | `tenants.update` | Update tenant |
| `DELETE` | `/{id}` | ✅ | `tenants.delete` | Delete tenant (supports cascade) |
| `GET` | `/{id}/stats` | ✅ | `tenants.view` | Tenant statistics |
| `GET` | `/{id}/settings` | ✅ | `tenants.view` | Tenant settings |
| `PUT` | `/{id}/settings` | ✅ | `tenants.update` | Update settings |
| `PUT` | `/{id}/permissions` | ✅ | `tenants.manage_permissions` | Update permission pool |
| `POST` | `/{id}/logo` | ✅ | `tenants.update` | Upload logo |

### Menu System (`/api/menus`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `menus.view` | All menu items (tree) |
| `GET` | `/my` | ✅ | — | My filtered menu |
| `GET` | `/my/overrides` | ✅ | — | My menu overrides |
| `POST` | `/` | ✅ | `menus.create` | Create menu item |
| `PUT` | `/{id}` | ✅ | `menus.update` | Update menu item |
| `DELETE` | `/{id}` | ✅ | `menus.delete` | Delete menu item |
| `POST` | `/reorder` | ✅ | `menus.update` | Reorder (drag-drop) |
| `POST` | `/visibility` | ✅ | `menus.update` | Set role visibility |
| `POST` | `/overrides` | ✅ | — | Save user/tenant override |
| `DELETE` | `/overrides/{id}` | ✅ | — | Delete override |

### Dashboard (`/api/dashboard`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/summary` | ✅ | `dashboard.view` | KPI summary |
| `GET` | `/login-activity` | ✅ | `dashboard.view` | Login charts |
| `GET` | `/recent-changes` | ✅ | `dashboard.view` | Recent entity changes |
| `GET` | `/event-distribution` | ✅ | `dashboard.view` | Event type pie chart |
| `GET` | `/security-events` | ✅ | `dashboard.view` | Security event summary |
| `GET` | `/top-blocked-ips` | ✅ | `dashboard.view` | Top blocked IPs |
| `GET` | `/export/overview` | ✅ | `dashboard.export` | Export overview (CSV/Excel/PDF) |
| `GET` | `/export/analytics` | ✅ | `dashboard.export` | Export analytics |
| `GET` | `/export/security` | ✅ | `dashboard.export` | Export security |

### Audit (`/api/audit`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/logs` | ✅ | `audit.view` | Paginated audit logs |
| `GET` | `/logs/{id}` | ✅ | `audit.view` | Log detail (with diff) |
| `GET` | `/export` | ✅ | `audit.export` | Export logs (CSV/Excel/PDF) |

### Recycle Bin (`/api/recycle-bin`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `recycle_bin.view` | List deleted items |
| `POST` | `/{type}/{id}/restore` | ✅ | `recycle_bin.restore` | Restore item |
| `POST` | `/bulk-restore` | ✅ | `recycle_bin.restore` | Bulk restore |

### Permissions (`/api/permissions`)

| Method | Route | Auth | Permission | Description |
|--------|-------|------|------------|-------------|
| `GET` | `/` | ✅ | `permissions.view` | List all permissions |
| `GET` | `/my` | ✅ | — | My assigned permissions |
| `GET` | `/{id}` | ✅ | `permissions.view` | Permission by ID |
| `GET` | `/categories` | ✅ | `permissions.view` | All categories |

### File Management

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/uploads` | ✅ | Chunked file upload |
| `GET` | `/api/downloads/{path}` | ✅ | Download file (resumable) |
| `POST` | `/api/downloads/session` | ✅ | Create download session |
| `GET` | `/api/downloads/session/{id}` | ❌ | Download via session |

### Utilities

| Route | Description |
|-------|-------------|
| `/hangfire` | Background jobs dashboard (if Hangfire provider enabled) |
| `/health` | Health check |
| `/health/ready` | Readiness probe |

---

## 🛡️ Security Highlights

| Feature | Description |
|---------|-------------|
| **Rate Limiting** | Per-endpoint rate limits with DDoS protection |
| **Global Exception Handling** | No stack trace leaks — structured error responses |
| **Encrypted IDs** | AES encryption for all entity IDs in API transit |
| **Field-Level Security** | Restricted fields per role per entity |
| **File Upload Security** | Extension whitelist, size limits, content-type validation |
| **Optimistic Concurrency** | `RowVersion` prevents lost updates |
| **Replay Prevention** | 2FA codes cannot be reused within 60 seconds |
| **Audit Pipeline** | Every mutation logged with old/new values diff |

---

## 📚 Documentation

| Category | Docs |
|----------|------|
| **Getting Started** | [Quick Setup](docs/getting-started.md) · [Database Config](docs/database-configuration.md) |
| **Architecture** | [Architecture Overview](docs/architecture.md) · [Technical Reference](docs/TECHNICAL_REFERENCE.md) · [Deep Analysis](docs/deep-analysis.md) |
| **Security** | [Authorization & RBAC](docs/authorization.md) |
| **Features** | [Authentication](docs/features/authentication.md) · [2FA](docs/features/two-factor-auth.md) · [Sessions](docs/features/session-management.md) · [Profile](docs/features/profile-management.md) · [Admins](docs/features/admin-management.md) · [Roles](docs/features/role-management.md) · [Permissions](docs/features/permission-system.md) · [Tenants](docs/features/tenant-management.md) · [Menus](docs/features/menu-system.md) · [Dashboard](docs/features/dashboard-analytics.md) · [Audit](docs/features/audit-logging.md) · [Recycle Bin](docs/features/recycle-bin.md) · [Files](docs/features/file-management.md) · [User Auth](docs/features/user-authentication.md) |
| **Tutorials** | [Add a Module](docs/tutorials/01-add-new-module.md) · [Add an Entity](docs/tutorials/02-add-entity.md) · [Add a Command](docs/tutorials/03-add-command.md) · [Add a Query](docs/tutorials/04-add-query.md) · [Add a Permission](docs/tutorials/05-add-permission.md) · [Add an Endpoint](docs/tutorials/06-add-api-endpoint.md) |

---

## 📊 Project Stats

| Metric | Count |
|--------|-------|
| **Domain Entities** | 15 (Admin, User, Role, Permission, Tenant, MenuItem, RefreshToken, OtpCode, etc.) |
| **Command Handlers** | 54+ |
| **Query Handlers** | 33+ |
| **API Controllers** | 13 |
| **Permission Categories** | 9 |
| **Supported Databases** | 3 (SQL Server, Oracle, PostgreSQL) |
| **Architecture Patterns** | NEXORA, DDD, Repository, UnitOfWork, Result Pattern, MediatR Pipeline |

---

## 🎯 For New Projects

1. Clone this template
2. Update `appsettings.json`:
   - Set `Database.Provider` and `ConnectionString`
   - **Change** `Jwt.Secret` (must be unique per project)
   - **Change** `IdEncryption.Key` (must be unique per project)
3. Run: `dotnet run --project src/Host/API`
4. Add your modules in `src/Modules/`

---

**Built with .NET 10, precision engineering, and zero compromises.**
