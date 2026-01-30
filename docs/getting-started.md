# Getting Started

## Prerequisites

- .NET 10 SDK
- SQL Server, Oracle, or PostgreSQL
- Visual Studio 2022 / VS Code / Rider

## Quick Start

### 1. Clone & Configure

```bash
git clone <repository-url>
cd Template.CQRS
```

### 2. Configure Database

Edit `src/Host/API/appsettings.json`:

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=.;Database=TemplateCQRS;Trusted_Connection=True;TrustServerCertificate=True"
  }
}
```

### 3. Run

```bash
dotnet run --project src/Host/API/API.csproj
```

### 4. Open Swagger

Navigate to: `https://localhost:5001` (or `http://localhost:5000`)

### 5. Login

**Default Admin:**

- Username: `superadmin`
- Password: `Admin@123`

## Project Structure

```
src/
├── Core/                      # Shared Kernel
│   ├── Core.Domain/          # Base entities, interfaces
│   ├── Core.Application/     # CQRS, behaviors, authorization
│   └── Core.Infrastructure/  # Database, services
├── Modules/
│   └── Identity/             # Authentication module
│       ├── Identity.Domain/
│       ├── Identity.Application/
│       └── Identity.Infrastructure/
└── Host/
    └── API/                  # Entry point, controllers
```

## Key Concepts

### CQRS Pattern

- **Commands**: Write operations (create, update, delete)
- **Queries**: Read operations (get, list, search)
- All return `Result<T>` for error handling

### Dynamic RBAC

- Permissions are created at runtime
- Roles are assigned permissions
- Admins are assigned roles (optionally scoped to tenants)

### Multi-Database

- Just change `appsettings.json`
- Supports SQL Server, Oracle, PostgreSQL
- Bool/Guid handling is automatic

## Next Steps

- [Add a new module](tutorials/01-add-new-module.md)
- [Understand the architecture](architecture.md)
- [Configure database](database-configuration.md)
