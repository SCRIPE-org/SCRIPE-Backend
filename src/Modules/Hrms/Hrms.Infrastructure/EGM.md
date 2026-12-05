# Hrms.Infrastructure Blueprint

## System Overview
EF Core 10 multi-provider persistence, repository, configuration, and seeding layer backing the `"hrms"` database schema across SQL Server, PostgreSQL, and Oracle.

## Infrastructure Boundaries
- **Multi-Provider Persistence (`Persistence/`)**: `HrmsDbContext`, `ProviderDbContexts` (`SqlServerHrmsDbContext`, `PostgreSqlHrmsDbContext`, `OracleHrmsDbContext`), `HrmsUnitOfWork`, and 34 fluent `Configurations/*Configuration.cs` mappings.
- **Repositories (`Persistence/Repositories/`)**: Concrete implementations for all HRMS repository interfaces with server-side search, sorting, pagination, and tenant/branch isolation filters.
- **Seeders & Sequences (`Persistence/HrmsModuleSeeder.cs`, `Persistence/Seeding/`)**: Production/reference seeding (default leave types, statutory config) separated from `HrmsDevDataSeeder` deterministic UAT personas/data, plus `EMP-{000000}` sequence floor synchronization via `EnsureEmployeeSequenceFloorsAsync`.

## Global Invariants
- Strict `BE-043` parity across SQL Server, PostgreSQL, and Oracle migrations (`scripe db diff --all-providers` = `0` pending model changes) with zero manual `.Sql(...)` migration scripts.
- All development seeders remain 2x idempotent and strictly excluded from production seeding paths.
