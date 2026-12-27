# SCRIPE Backend Documentation

> Comprehensive documentation for the .NET 8 SCRIPE Modular Monolith Backend — 18 controllers, ~400 endpoints, multi-database, multi-tenant.

---

## Quick Start

| Step | Command |
|------|---------|
| 1. Configure DB | Edit `src/Host/API/appsettings.json` → set `Database.Provider` and `ConnectionString` |
| 2. Run migrations | `dotnet ef database update -p src/Modules/Identity/Identity.Infrastructure -s src/Host/API` |
| 3. Start API | `dotnet run --project src/Host/API` |
| 4. Open Swagger | Navigate to `https://localhost:5035/swagger` |
| 5. Login | Use the configured platform User `superadmin` and the local seed password. |

- **[🚀 Full Getting Started Guide](getting-started.md)**
- **[🗄️ Database Configuration](database-configuration.md)**
- **[📋 Full Summary](../SUMMARY.md)**

---

## Architecture

| Document | Description | Depth |
|----------|-------------|-------|
| [Architecture Overview](architecture.md) | SCRIPE, DDD, Clean Architecture layers | Deep |
| [Technical Reference](TECHNICAL_REFERENCE.md) | Security pipeline, tenancy, middleware | Deep |
| [Deep Internal Analysis](deep-analysis.md) | For architects & senior engineers | Expert |
| [Authorization System](authorization.md) | Dynamic RBAC, permission flow, guards | Deep |
| [Specification Pattern](specification-pattern.md) | Query encapsulation, composable specs | Deep |
| [Cloud Storage](cloud-storage-abstraction.md) | Multi-provider blob storage | Deep |
| [Database Seeder](database-seeder-architecture.md) | Two-tier production & dev seeding architecture | Deep |
| [Messaging Center](messaging-communication-center.md) | Email queues, notification hubs | Deep |
| [Webhook System](webhook-system.md) | Subscriptions, HMAC, retry policies | Very deep |

---

## Feature Documentation

Detailed per-feature deep dives explaining how each feature works end-to-end:

### Security & Authentication

| Feature | Guide | Endpoints |
|---------|-------|-----------|
| 🔐 Operational User authentication | [authentication.md](features/authentication.md) | Login, JWT, refresh, logout |
| 🛡️ Two-Factor Auth | [two-factor-auth.md](features/two-factor-auth.md) | TOTP setup, verify, backup codes |
| 📱 Sessions | [session-management.md](features/session-management.md) | Active sessions, revoke |
| 🛡️ Defense-in-Depth | [defense-in-depth.md](features/defense-in-depth.md) | CSRF, rate limiting, replay protection |

### Entity Management

| Feature | Guide | Endpoints |
|---------|-------|-----------|
| 👥 Operational User management | [user-management.md](features/user-management.md) | CRUD, bulk ops, impersonation, transfer |
| 👤 Profile | [profile-management.md](features/profile-management.md) | GetMe, update, avatar, password |
| 🎭 Role Management | [role-management.md](features/role-management.md) | CRUD, permissions, clone |
| 🔑 Permissions | [permission-system.md](features/permission-system.md) | Seeded perms, categories, RBAC |
| 🏢 Tenant Management | [tenant-management.md](features/tenant-management.md) | Hierarchy, settings, permissions, logo |
| 👤 CustomerAccount authentication | [user-authentication.md](features/user-authentication.md) | Register, verify, external providers |

### Platform Features

| Feature | Guide | Endpoints |
|---------|-------|-----------|
| 📋 Menu System | [menu-system.md](features/menu-system.md) | CRUD, reorder, visibility, overrides |
| 📊 Dashboard | [dashboard-analytics.md](features/dashboard-analytics.md) | KPIs, charts, security events |
| 📜 Audit Logging | [audit-logging.md](features/audit-logging.md) | Pipeline, search, detail, export |
| 🗑️ Recycle Bin | [recycle-bin.md](features/recycle-bin.md) | Soft delete, restore, bulk restore |
| 📁 File Management | [file-management.md](features/file-management.md) | Upload, download, resumable |
| 🔔 Notifications | [notification-center.md](features/notification-center.md) | Real-time, read/unread, SignalR |

### Infrastructure

| Feature | Guide | Endpoints |
|---------|-------|-----------|
| 🔗 Distributed Systems | [distributed-systems.md](features/distributed-systems.md) | Event bus, outbox, locking, sagas |
| 🔀 Mono ↔ Micro | [mono-micro-toggle.md](features/mono-micro-toggle.md) | Per-module DB, YARP gateway, Docker |
| 📡 Observability | [observability.md](features/observability.md) | Logging, tracing, health checks |

---

## Tutorials

Step-by-step guides for extending the platform:

| # | Tutorial | What You'll Build | Lines |
|---|----------|------------------|-------|
| 1 | [Add a Module](tutorials/01-add-new-module.md) | Complete new business module | 306 |
| 2 | [Add an Entity](tutorials/02-add-entity.md) | Domain entities & repositories | 122 |
| 3 | [Add a Command](tutorials/03-add-command.md) | SCRIPE write operations | 167 |
| 4 | [Add a Query](tutorials/04-add-query.md) | SCRIPE read operations | 197 |
| 5 | [Add a Permission](tutorials/05-add-permission.md) | Dynamic RBAC permissions | 155 |
| 6 | [Add an API Endpoint](tutorials/06-add-api-endpoint.md) | Controllers & routing | 229 |

---

## Other Resources

- [Database Configuration](database-configuration.md) — SQL Server, Oracle, PostgreSQL setup
- [Migration Guide](migration-guide.md) — Create, apply, and rollback migrations
