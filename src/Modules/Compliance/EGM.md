# Compliance Blueprint

## System Overview
Sovereign privacy, governance, and regulatory compliance module (`net10.0`) owning regulation profiles, consent purposes, append-only consent ledgers and materialized snapshots, Data Subject Request (DSR) orchestration and status history, retention policies and executions, data inventory, and compliance reporting.

## Subdirectories & System Boundaries
- **Compliance.Domain**: [./Compliance.Domain/EGM.md](./Compliance.Domain/EGM.md) - 11 domain entities (`RegulationProfile`, `ConsentPurpose`, `ConsentRecord`, `ConsentSnapshot`, `DataSubjectRequest`, `DsrStatusHistory`, `DsrModuleExecution`, `RetentionPolicy`, `RetentionExecution`, `DataInventoryItem`, `ComplianceReport`), enums, domain events, repository interfaces, and `ComplianceSpecifications`.
- **Compliance.Application**: [./Compliance.Application/EGM.md](./Compliance.Application/EGM.md) - AstraFlow CQRS commands/queries across Consent, DSR, Retention, Regulations, DataInventory, Reports, and Dashboard, FluentValidation suites, `ComplianceTenantScopeHelper`, `ComplianceReportExportRedactionHelper`, `ComplianceWebhookEventCatalog`, and `ComplianceEntityTypeCatalog`.
- **Compliance.Infrastructure**: [./Compliance.Infrastructure/EGM.md](./Compliance.Infrastructure/EGM.md) - Multi-provider `ComplianceDbContext` (`"compliance"` schema), 6 `IAutoRegisteredJob` workers (`DsrExecutionJob`, `DsrEscalationJob`, `DsrExportCleanupJob`, `RetentionEnforcementJob`, `ConsentExpiryJob`, `ComplianceSoftDeleteCleanupJob`), `IUserDataProvider`/`IUserDataAnonymizer` participants, 3-TX receipts, seeders, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"compliance"` schema via `ComplianceDbContext` (`SqlServerComplianceDbContext`, `OracleComplianceDbContext`, `PostgreSqlComplianceDbContext`) with `ApplyTenantFilters(modelBuilder)` and `IncludeOutboxInMigrations = true` (14 mapped entities total, 14/14 RLS-protected).
  - **`StrictTenant` (2, non-nullable `Guid TenantId`)**: `ConsentRecord` (`consent_records`), `ConsentSnapshot` (`consent_snapshots`) — strict `tenant_id = current_tenant_id` on `USING` and `WITH CHECK`.
  - **`HybridStrict` (4, nullable `Guid? TenantId`)**: `ComplianceReport` (`compliance_reports`), `DataSubjectRequest` (`data_subject_requests`), `DsrModuleExecution` (`dsr_module_executions`, denormalized `TenantId`), `DsrStatusHistory` (`dsr_status_histories`, denormalized `TenantId`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)`.
  - **`HybridGlobalInheritedRead` (2, nullable `Guid? TenantId`)**: `RetentionPolicy` (`retention_policies`) and `DataInventoryItem` (`data_inventory_items`) — `SELECT` allows tenant read of `tenant_id IS NULL` platform rows, while `INSERT/UPDATE/DELETE` stay strictly tenant-fenced.
  - **`ChildParentScoped` (1)**: `RetentionExecution` (`retention_executions`, FK `RetentionPolicyId` -> `RetentionPolicy`, `AllowPlatformScope = true`, `InheritParentGlobalRead = false`) — operational retention job logs stay strictly tenant-isolated and never inherit global policy reads (platform scope retains audit visibility).
  - **`PlatformGlobalWriteFenced` (2)**: `RegulationProfile` (`regulation_profiles`), `ConsentPurpose` (`consent_purposes`) — globally readable (`SELECT`), while writes require platform scope or explicit elevation.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Cross-Module DSR Federation**: Orchestrates cross-module access and erasure strictly through Core `IUserDataProvider` and `IUserDataAnonymizer` registrations with zero peer `<ProjectReference>`.
- **Append-Only Consent Ledger & Safe Report Exports**: `ConsentRecord` is append-only with `ConsentSnapshot` as the materialized state; report exports apply `ComplianceReportExportRedactionHelper`.

## Global Side Effects
- Persists compliance records and transactional outbox messages to `"compliance"` across SQL Server, PostgreSQL, and Oracle; schedules 6 `IAutoRegisteredJob` workers for DSR execution/escalation/cleanup, retention enforcement, consent expiry, and soft-delete cleanup; emits compliance webhook events; registers `/api/v1/compliance`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Compliance.Application.Tests/Compliance.Application.Tests.csproj`
