# Hrms.Infrastructure Blueprint

## System Overview
EF Core 10 multi-provider persistence, repository, configuration, and seeding layer backing the `"hrms"` database schema across SQL Server, PostgreSQL, and Oracle.

## Infrastructure Boundaries
- **Multi-Provider Persistence (`Persistence/`)**: `HrmsDbContext`, `ProviderDbContexts` (`SqlServerHrmsDbContext`, `PostgreSqlHrmsDbContext`, `OracleHrmsDbContext`), `HrmsUnitOfWork`, and 34 fluent `Configurations/*Configuration.cs` mappings.
- **Cross-Module Personnel Adapter (`Services/`)**: `StaffReader` (`IStaffReader` for internal HRMS queries) and `HrmsPersonnelDirectoryReader` (registered via `TryAddEnumerable` as `IPersonnelDirectorySource` with `PersonnelSource.Hrms` / `Hrms.Enabled` without overriding Core `CompositePersonnelDirectoryReader`; fallback source is `ContactsPersonnelDirectoryReader` with `PersonnelSource.Contacts = 1`).
- **Repositories (`Persistence/Repositories/`)**: Concrete implementations for all HRMS repository interfaces with server-side search, sorting, pagination, and tenant/branch isolation filters.
- **Seeders & Sequences (`Persistence/HrmsModuleSeeder.cs`, `Persistence/Seeding/`)**: Production/reference seeding (default leave types, statutory config) separated from `HrmsDevDataSeeder` deterministic UAT personas/data, plus `EMP-{000000}` sequence floor synchronization via `EnsureEmployeeSequenceFloorsAsync`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"hrms"` schema via `HrmsDbContext` (38 entities across PG/SQL/Oracle, 38/38 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (35, nullable `Guid? TenantId`)**: All 35 HRMS domain tables (`staff_members`, `employment_contracts`, `attendance_records`, `leave_requests`, `payroll_runs`, `candidates`, etc.).
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).

## Global Invariants
- Strict `BE-043` parity across SQL Server, PostgreSQL, and Oracle migrations (`scripe db diff --all-providers` = `0` pending model changes) with zero manual `.Sql(...)` migration scripts.
- All development seeders remain 2x idempotent and strictly excluded from production seeding paths.
