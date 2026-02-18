# Template.CQRS Documentation

> Comprehensive documentation for the .NET 10 CQRS Modular Monolith Template

## Quick Links

- **[📋 Full Summary](../SUMMARY.md)** — Everything in one page
- **[🚀 Getting Started](getting-started.md)** — Setup in 5 minutes
- **[🗄️ Database Config](database-configuration.md)** — Multi-database support

---

## Architecture

- [Architecture Overview](architecture.md) — CQRS, DDD, layers
- [Technical Reference](TECHNICAL_REFERENCE.md) — Deep dive: security, pipeline, tenancy
- [Deep Internal Analysis](deep-analysis.md) — 🧠 For architects & seniors
- [Authorization System](authorization.md) — Dynamic RBAC, permissions, guards

---

## Feature Documentation

Detailed per-feature deep dives explaining how each feature works end-to-end:

| Feature | Guide | Description |
|---------|-------|-------------|
| 🔐 Authentication | [authentication.md](features/authentication.md) | Admin login, JWT, refresh, logout |
| 🛡️ Two-Factor Auth | [two-factor-auth.md](features/two-factor-auth.md) | TOTP setup, verify, disable, backup codes |
| 📱 Sessions | [session-management.md](features/session-management.md) | Active sessions, revoke |
| 👤 Profile | [profile-management.md](features/profile-management.md) | GetMe, update, avatar, change password |
| 👥 Admin Management | [admin-management.md](features/admin-management.md) | CRUD, bulk ops, roles, impersonation, transfer |
| 🎭 Role Management | [role-management.md](features/role-management.md) | CRUD, permissions, clone |
| 🔑 Permissions | [permission-system.md](features/permission-system.md) | Seeded perms, categories, RBAC flow |
| 🏢 Tenant Management | [tenant-management.md](features/tenant-management.md) | CRUD, hierarchy, settings, permissions, logo |
| 📋 Menu System | [menu-system.md](features/menu-system.md) | CRUD, reorder, visibility, overrides |
| 📊 Dashboard | [dashboard-analytics.md](features/dashboard-analytics.md) | KPIs, charts, security events, exports |
| 📜 Audit Logging | [audit-logging.md](features/audit-logging.md) | Pipeline, search, detail, export |
| 🗑️ Recycle Bin | [recycle-bin.md](features/recycle-bin.md) | Soft delete, restore, bulk restore |
| 📁 File Management | [file-management.md](features/file-management.md) | Upload, download, resumable, sessions |
| 👤 User Auth | [user-authentication.md](features/user-authentication.md) | Register, verify, external providers, 2FA |
| 🔗 Distributed Systems | [distributed-systems.md](features/distributed-systems.md) | Event bus, outbox, locking, sagas, resilience |
| 🔀 Mono ↔ Micro Toggle | [mono-micro-toggle.md](features/mono-micro-toggle.md) | Architecture mode, per-module DB, YARP gateway, Docker |
| 🛡️ Defense-in-Depth | [defense-in-depth.md](features/defense-in-depth.md) | CSRF, per-user rate limiting, replay protection |

---

## Tutorials

Step-by-step guides for extending the template:

| # | Tutorial | What You'll Learn |
|---|----------|------------------|
| 1 | [Add a Module](tutorials/01-add-new-module.md) | Create a complete new module |
| 2 | [Add an Entity](tutorials/02-add-entity.md) | Domain entities & repositories |
| 3 | [Add a Command](tutorials/03-add-command.md) | CQRS write operations |
| 4 | [Add a Query](tutorials/04-add-query.md) | CQRS read operations |
| 5 | [Add a Permission](tutorials/05-add-permission.md) | Dynamic RBAC |
| 6 | [Add an API Endpoint](tutorials/06-add-api-endpoint.md) | Controllers & routing |

---

## Other

- [Database Configuration](database-configuration.md) — SQL Server, Oracle, PostgreSQL setup
- [Migration Guide](migration-guide.md) — Database migration patterns
