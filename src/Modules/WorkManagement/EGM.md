# WorkManagement Blueprint

## System Overview
Sovereign operational work-item and follow-up task management module (`net10.0`) providing tenant-scoped task tracking, priority/status lifecycles, access-guarded queries, and cross-module CRM follow-up task orchestration.

## Subdirectories & System Boundaries
- **WorkManagement.Domain**: [./WorkManagement.Domain/EGM.md](./WorkManagement.Domain/EGM.md) - `WorkItem` aggregate, `WorkItemStatus` and `WorkItemPriority` enums, `IWorkItemRepository`, and `WorkItemSearchSpec`.
- **WorkManagement.Application**: [./WorkManagement.Application/EGM.md](./WorkManagement.Application/EGM.md) - AstraFlow CQRS commands/queries for `WorkItem` CRUD, `WorkItemAccessGuard`, `WorkItemMaps`, `WorkManagementEntityTypeCatalog`, and `WorkManagementEntityExistenceChecker`.
- **WorkManagement.Infrastructure**: [./WorkManagement.Infrastructure/EGM.md](./WorkManagement.Infrastructure/EGM.md) - Multi-provider `WorkManagementDbContext` (`"workmanagement"` schema), `CrmFollowUpTaskService` (`ICrmFollowUpTaskService`), 3-TX receipt registration (`AddModuleReceiptContext<WorkManagementDbContext>("WorkManagement")`), PBAC/menu/feature providers, seeders, and `WorkManagementSoftDeleteCleanupJob`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"workmanagement"` schema via `WorkManagementDbContext` (`SqlServerWorkManagementDbContext`, `OracleWorkManagementDbContext`, `PostgreSqlWorkManagementDbContext`, 4 mapped entities across all 3 providers, 4/4 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (1, nullable `Guid? TenantId`)**: `WorkItem` (`work_items`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).

## Global Invariants
- **Cross-Module CRM Follow-Up Contract**: CRM creates and queries follow-up work items exclusively through Core's `ICrmFollowUpTaskService` implemented by `CrmFollowUpTaskService` — zero peer `<ProjectReference>`.
- **Access-Guarded Work Item Reads**: `WorkItemAccessGuard` enforces tenant/assignee/permission boundaries on work item retrieval.
- **Centralized Audit & Notification SSoT**: Audit logs and notifications remain owned by Identity (`WorkManagementDbContext` does NOT implement `IAuditDbContext` or `INotificationDbContext`).

## Global Side Effects
- Persists to `"workmanagement"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; registers `/api/v1/work-items`; schedules `WorkManagementSoftDeleteCleanupJob`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/WorkManagement.Application.Tests/WorkManagement.Application.Tests.csproj`
