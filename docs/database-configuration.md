# Database Configuration

## Overview

Template.NEXORA supports multiple databases with zero code changes. Just update `appsettings.json`.

## Configuration

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "...",
    "EnableRetryOnFailure": true,
    "MaxRetryCount": 3,
    "CommandTimeout": 30,
    "Schema": null
  }
}
```

## Providers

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
    "ConnectionString": "Data Source=//localhost:1521/XE;User Id=NEXORA;Password=NEXORA;",
    "Schema": "NEXORA"
  }
}
```

### PostgreSQL

```json
{
  "Database": {
    "Provider": "PostgreSql",
    "ConnectionString": "Host=localhost;Port=5432;Database=templateNEXORA;Username=postgres;Password=postgres"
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

The system auto-detects the provider from the connection string format.

## Type Mappings

| .NET Type  | SQL Server         | Oracle        | PostgreSQL   |
| ---------- | ------------------ | ------------- | ------------ |
| `bool`     | `bit`              | `NUMBER(1)`   | `boolean`    |
| `Guid`     | `uniqueidentifier` | `RAW(16)`     | `uuid`       |
| `DateTime` | `datetime2`        | `TIMESTAMP`   | `timestamp`  |
| `string`   | `nvarchar(n)`      | `VARCHAR2(n)` | `varchar(n)` |

**All type conversions are handled automatically!**

## Naming Conventions

| Provider   | Table Names | Column Names |
| ---------- | ----------- | ------------ |
| SQL Server | PascalCase  | PascalCase   |
| Oracle     | UPPERCASE   | UPPERCASE    |
| PostgreSQL | snake_case  | snake_case   |

## Schema Support

For Oracle or multi-tenant scenarios, specify a schema:

```json
{
  "Database": {
    "Schema": "MY_SCHEMA"
  }
}
```

## Migrations

Migrations are handled by EF Core and stored in `Identity.Infrastructure`.

```bash
# Add migration
dotnet ef migrations add InitialCreate -p src/Modules/Identity/Identity.Infrastructure -s src/Host/API

# Update database
dotnet ef database update -p src/Modules/Identity/Identity.Infrastructure -s src/Host/API
```

## How It Works

The database abstraction is implemented in:

| File                     | Purpose                                  |
| ------------------------ | ---------------------------------------- |
| `DatabaseOptions.cs`     | Configuration model with auto-detection  |
| `DatabaseExtensions.cs`  | `AddDatabase<T>()` extension method      |
| `DatabaseConventions.cs` | Type mappings per provider               |
| `BaseDbContext.cs`       | Base context with soft delete & auditing |
