# Getting Started

> From zero to running API in under 5 minutes.

---

## Prerequisites

| Requirement | Version | Check Command |
|-------------|---------|--------------|
| **.NET SDK** | 8.0+ | `dotnet --version` |
| **Database** | SQL Server 2019+, Oracle 19c+, or PostgreSQL 14+ | — |
| **IDE** | Visual Studio 2022, VS Code, or JetBrains Rider | — |
| **EF Core CLI** (optional) | Latest | `dotnet tool install --global dotnet-ef` |
| **Docker** (optional) | 24+ | `docker --version` |

---

## Quick Start

### 1. Clone & Open

```bash
git clone <repository-url>
cd SCRIPE-Backend
```

Open `SCRIPE-Backend.slnx` in your IDE.

### 2. Configure Database

Edit `src/Host/API/appsettings.json`:

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=.;Database=SCRIPE;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

**Other databases:**

```json
// PostgreSQL
{ "Provider": "PostgreSQL", "ConnectionString": "Host=localhost;Database=scripe;Username=admin;Password=secret" }

// Oracle
{ "Provider": "Oracle", "ConnectionString": "User Id=admin;Password=secret;Data Source=localhost:1521/SCRIPE" }
```

### 3. Apply Migrations

```bash
dotnet ef database update \
  -p src/Modules/Identity/Identity.Infrastructure \
  -s src/Host/API
```

This creates all tables, seeds permissions, and creates the default super admin.

### 4. Run the API

```bash
dotnet run --project src/Host/API
```

### 5. Open Swagger

Navigate to `https://localhost:5035/swagger` — you'll see all 18 controllers with ~400 endpoints.

### 6. Login

**Default Super Admin:**

| Field | Value |
|-------|-------|
| Email | `admin-seif@scripe.org` |
| Password | `P@ssw0rd` |

---

## Project Structure

```
SCRIPE-Backend/
├── src/
│   ├── Core/                          # Shared Kernel (no business logic)
│   │   ├── Core.Domain/              # Base entities, value objects, interfaces
│   │   ├── Core.Application/         # SCRIPE abstractions, pipeline behaviors, validation
│   │   └── Core.Infrastructure/      # EF Core, caching, email, storage, resilience
│   ├── Modules/
│   │   └── Identity/                 # Identity & Access Management module
│   │       ├── Identity.Domain/      # Admin, Role, Tenant, Permission entities
│   │       ├── Identity.Application/ # Commands, Queries, Handlers, DTOs
│   │       └── Identity.Infrastructure/ # Repositories, DbContext, Migrations
│   └── Host/
│       └── API/                      # Entry point — Controllers, Middleware, DI
├── tests/                             # Unit & integration tests
├── docs/                              # This documentation
├── docker-compose.yml                 # Multi-service Docker setup
├── docker-compose.monolith.yml        # Single-service Docker setup
└── Dockerfile                         # API container image
```

---

## Key Architecture Concepts

### SCRIPE Pattern

Every operation is either a **Command** (write) or **Query** (read):

```
Command: CreateAdminCommand → CreateAdminHandler → Result<AdminResponse>
Query:   GetAdminsQuery     → GetAdminsHandler   → Result<PagedResult<AdminResponse>>
```

All handlers return `Result<T>` — no exceptions for business logic errors.

### AstraFlow Pipeline

Every command/query passes through:

```
Request → ValidationBehavior → AuthorizationBehavior → CachingBehavior → Handler → Response
```

### Dynamic RBAC

- Permissions are **system-seeded** (e.g., `admins.view`, `roles.create`)
- Roles are **tenant-scoped** — each tenant has its own roles
- Admins are assigned roles → inheriting their permissions
- Protected admins have locked permissions that cannot be removed

### Multi-Database

Change `appsettings.json` → run migrations → done. No code changes needed.

---

## Docker Quick Start

```bash
# PostgreSQL + Redis + API
docker-compose up -d

# Or monolith mode
docker-compose -f docker-compose.monolith.yml up -d
```

---

## Next Steps

| Goal | Guide |
|------|-------|
| Understand the architecture | [Architecture Overview](architecture.md) |
| Add a new business module | [Tutorial: Add a Module](tutorials/01-add-new-module.md) |
| Configure multi-database | [Database Configuration](database-configuration.md) |
| Explore all features | [Feature Documentation](README.md#feature-documentation) |
| Deep technical reference | [Technical Reference](TECHNICAL_REFERENCE.md) |
