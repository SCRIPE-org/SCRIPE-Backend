# WorkManagement.Infrastructure

## Overview
Multi-provider EF Core persistence (`workmanagement` schema), CRM follow-up task contract implementation, 3-TX idempotency receipts, PBAC/menu/feature providers, seeders, and soft-delete cleanup worker (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddWorkManagementModule(IServiceCollection, IConfiguration)` — registers `AddWorkManagementApplication`, multi-provider `WorkManagementDbContext` (`SqlServerWorkManagementDbContext`, `OracleWorkManagementDbContext`, `PostgreSqlWorkManagementDbContext`), `AddOutboxProcessing<WorkManagementDbContext>()`, `AddModuleReceiptContext<WorkManagementDbContext>("WorkManagement")`, `IWorkManagementUnitOfWork` (`WorkManagementUnitOfWork`), `IWorkItemRepository` (`WorkItemRepository`), cross-module contract `ICrmFollowUpTaskService` (`CrmFollowUpTaskService`), `WorkManagementSoftDeleteCleanupJob` (`IAutoRegisteredJob`), `WorkManagementModuleRegistration` (`/api/v1/work-items`), `WorkManagementModuleSeeder`, `WorkManagementDevDataSeeder`, `WorkManagementPermissionProvider`, `WorkManagementMenuProvider`, `WorkManagementFeatureProvider`
- **Persistence (`./Persistence/`)**: `WorkManagementDbContext` (schema `"workmanagement"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `WorkItemConfiguration`, `WorkItemRepository`, `WorkManagementUnitOfWork`, `WorkManagementModuleSeeder`, `WorkManagementDevDataSeeder`
- **Services, Providers & Jobs (`./Services/`, `./Providers/`, `./BackgroundJobs/`)**: `CrmFollowUpTaskService`; `WorkManagementPermissionProvider`, `WorkManagementMenuProvider`, `WorkManagementFeatureProvider`; `WorkManagementSoftDeleteCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"workmanagement"` schema via `WorkManagementDbContext` (4 entities across PG/SQL/Oracle, 4/4 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (1, nullable `Guid? TenantId`)**: `work_items`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).

## Invariants
- **Centralized Audit & Notification Boundary**: `WorkManagementDbContext` does NOT implement `IAuditDbContext` or `INotificationDbContext`.
- **Cross-Module Contract Ownership**: `CrmFollowUpTaskService` implements `Core.Application.Abstractions.Crm.ICrmFollowUpTaskService` strictly within the caller's ambient tenant scope.
- **Zero Peer `<ProjectReference>`**: `WorkManagement.Infrastructure.csproj` references only `WorkManagement.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD operations in `"workmanagement"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox events; schedules `WorkManagementSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/WorkManagement.Application.Tests/WorkManagement.Application.Tests.csproj`
