# DataTransfer Blueprint

## System Overview
Sovereign interactive bulk data exchange, branded reporting, and synchronous transactional document generation studio (`net10.0`) organized into three cohesive vertical slices (`DataExchange`, `Reporting`, `Governance`).

## Subdirectories & System Boundaries
- **DataTransfer.Domain**: [./DataTransfer.Domain/EGM.md](./DataTransfer.Domain/EGM.md) - `DataTransferJob`, `SavedMappingPreset`, and `ExternalLegacyKeyMap` entities, `DataTransferEnums`, and `DataExchangeJobCompletedEvent`.
- **DataTransfer.Application**: [./DataTransfer.Application/EGM.md](./DataTransfer.Application/EGM.md) - Vertical slices (`Slices/DataExchange/`, `Slices/Reporting/`, `Slices/Governance/`) with AstraFlow CQRS commands/queries, FluentValidation validators, compile-time mappings (`DataTransferMaps`), `DataTransferOptions`, and orchestrator/worker contracts.
- **DataTransfer.Infrastructure**: [./DataTransfer.Infrastructure/EGM.md](./DataTransfer.Infrastructure/EGM.md) - Multi-provider `DataTransferDbContext` (`"datatransfer"` schema), `DataExchangeOrchestrator`, `ReportOrchestrator`, `DocumentBrandContextResolver`, `TransactionalDocumentOrchestrator`, bounded fair `DataTransferImmediateWorker`, OpenTelemetry `DataTransferMetrics`, 3 `IAutoRegisteredJob` workers, 3-TX receipts, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"datatransfer"` schema via `DataTransferDbContext` (`SqlServerDataTransferDbContext`, `OracleDataTransferDbContext`, `PostgreSqlDataTransferDbContext`) with `IncludeOutboxInMigrations = true`, `ApplyTenantFilters(modelBuilder)`, and `ApplyRowSecurityFilters(modelBuilder)` (6 mapped entities total, 6/6 RLS-protected).
  - **`HybridStrict` (3, nullable `Guid? TenantId`)**: `DataTransferJob` (`data_transfer_jobs`), `SavedMappingPreset` (`saved_mapping_presets`), `ExternalLegacyKeyMap` (`external_legacy_key_maps`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Zero Circular DI & Normal-RLS Reporting**:
  - `TransactionalDocumentOrchestrator : IDocumentGenerationService` has zero dependency on `IReportDatasetProvider` or `IEntityDataExchangeProvider` and persists zero background jobs/blobs.
  - `ReportOrchestrator` never injects `IDocumentGenerationService` and executes `IReportDatasetProvider.BuildDatasetAsync` strictly under normal tenant DB-RLS (elevating only for `"datatransfer"` job ledger writes).
  - `AsyncLocal<bool>` re-entrancy guards prevent recursive orchestration across all pipelines.
- **Provider-Driven Cross-Module Exchange**: Discovers target entities (including `contacts.person`, `contacts.organization`, and `contacts.contact-point` [normalized alias `contacts.contact_point`]) and report datasets solely through Core contracts (`IEntityDataExchangeProvider`, `IReportDatasetProvider`, `IEntityLookupProvider`, `ICustomFieldBatchDataExchangeBridge`) with zero peer `<ProjectReference>`.
- **Export, Branding & Cancellation Safety**: Exports enforce FLS filtering and formula-injection guards; `DocumentBrandContextResolver` retrieves logos internally (zero arbitrary external HTTP calls) with WCAG >= 4.5:1 contrast and non-leaking white-label monogram fallback; running import/export/report jobs stream progress heartbeats and honor cooperative/DB cancellation.

## Global Side Effects
- Persists transfer/report jobs, presets, legacy key maps, and transactional outbox rows in `"datatransfer"` across SQL Server, PostgreSQL, and Oracle; runs bounded fair `DataTransferImmediateWorker` and schedules `DataTransferJobProcessorJob`, `DataTransferArtifactCleanupJob`, and `DataTransferSoftDeleteCleanupJob`; registers `/api/v1/data-transfer` and `/api/v1/reports`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/DataTransfer.Application.Tests/DataTransfer.Application.Tests.csproj`
