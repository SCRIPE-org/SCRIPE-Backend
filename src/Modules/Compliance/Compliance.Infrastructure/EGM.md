# Compliance.Infrastructure

## Overview
Multi-provider EF Core persistence (`compliance` schema), DSR/retention/consent background workers, Compliance's own DSR data provider/anonymizer participants, seeders, and PBAC/menu/feature providers.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddComplianceModule(IServiceCollection, IConfiguration)` — registers `AddComplianceApplication`, multi-provider `ComplianceDbContext` (`SqlServerComplianceDbContext`, `OracleComplianceDbContext`, `PostgreSqlComplianceDbContext`), `AddOutboxProcessing<ComplianceDbContext>()`, `AddModuleReceiptContext<ComplianceDbContext>("Compliance")`, `IComplianceUnitOfWork`, all 10 domain repositories, 6 `IAutoRegisteredJob` workers (`ComplianceSoftDeleteCleanupJob`, `DsrExecutionJob`, `DsrEscalationJob`, `DsrExportCleanupJob`, `RetentionEnforcementJob`, `ConsentExpiryJob`), `IUserDataProvider` -> `ComplianceUserDataProvider`, `IUserDataAnonymizer` -> `ComplianceUserDataAnonymizer`, `CompliancePermissionProvider`, `ComplianceMenuProvider`, `ComplianceFeatureProvider`, `ComplianceModuleRegistration` (`/api/v1/compliance`), `ComplianceStartupSeeder`, and `ComplianceDevDataSeeder`
- **Persistence (`./Persistence/`)**: `ComplianceDbContext` (`ModuleName = "Compliance"`, `Schema = "compliance"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `ComplianceUnitOfWork`, 6 repository files, entity configurations, and production/dev seeders (`RegulationProfileSeeder`, `ConsentPurposeSeeder`, `RetentionPolicySeeder`, `DataInventorySeeder`, `ComplianceDevDataSeeder`)
- **Background Jobs (`./BackgroundJobs/`)**: `DsrExecutionJob` (`DsrExecutionJob.cs`, `DsrExecutionJob.Execution.cs`), `DsrEscalationJob`, `DsrExportCleanupJob`, `RetentionEnforcementJob`, `ConsentExpiryJob`, `ComplianceSoftDeleteCleanupJob`
- **Compliance Participants (`./Compliance/`)**: `ComplianceUserDataProvider`, `ComplianceUserDataAnonymizer`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`compliance` schema, `ComplianceDbContext`, 14/14 RLS-protected)**:
  - **`StrictTenant` (2, non-nullable `Guid TenantId`)**: `ConsentRecord` (`consent_records`), `ConsentSnapshot` (`consent_snapshots`) — strict `tenant_id = current_tenant_id`.
  - **`HybridStrict` (4, nullable `Guid? TenantId`)**: `ComplianceReport` (`compliance_reports`), `DataSubjectRequest` (`data_subject_requests`), `DsrModuleExecution` (`dsr_module_executions`, denormalized `TenantId`), `DsrStatusHistory` (`dsr_status_histories`, denormalized `TenantId`) — strict platform-or-tenant isolation.
  - **`HybridGlobalInheritedRead` (2, nullable `Guid? TenantId`)**: `RetentionPolicy` (`retention_policies`) and `DataInventoryItem` (`data_inventory_items`) — `SELECT` allows tenant read of `tenant_id IS NULL` platform templates, while writes remain strictly tenant-fenced.
  - **`ChildParentScoped` (1)**: `RetentionExecution` (`retention_executions`, FK `RetentionPolicyId` -> `RetentionPolicy`, `AllowPlatformScope = true`, `InheritParentGlobalRead = false`) — tenant-isolated operational logs that never inherit global policy reads.
  - **`PlatformGlobalWriteFenced` (2)**: `RegulationProfile` (`regulation_profiles`), `ConsentPurpose` (`consent_purposes`) — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Zero Peer `<ProjectReference>`**: References only `Compliance.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and mutations in `"compliance"` across SQL Server, PostgreSQL, and Oracle; orchestrates cross-module DSR exports/anonymization and retention purges via 6 scheduled workers.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
