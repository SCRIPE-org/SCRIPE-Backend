# DataTransfer Blueprint

## System Overview
Sovereign interactive bulk data exchange studio (`net10.0`) orchestrating schema-aware XLSX/CSV/TSV inspection, column mapping presets, dry-run validation, multi-sheet topological import with external legacy key mapping, formula-guarded/FLS-filtered streaming export, and immediate channel + scheduled background job execution.

## Subdirectories & System Boundaries
- **DataTransfer.Domain**: [./DataTransfer.Domain/EGM.md](./DataTransfer.Domain/EGM.md) - `DataTransferJob`, `SavedMappingPreset`, and `ExternalLegacyKeyMap` entities, `DataTransferEnums`, and `DataExchangeJobCompletedEvent`.
- **DataTransfer.Application**: [./DataTransfer.Application/EGM.md](./DataTransfer.Application/EGM.md) - AstraFlow CQRS commands/queries, FluentValidation validators, compile-time mappings (`DataTransferMaps`), and abstractions (`IDataExchangeOrchestrator`, `IDataTransferUnitOfWork`, `IDataTransferJobWakeupSignal`, `IDataTransferCancellationRegistry`).
- **DataTransfer.Infrastructure**: [./DataTransfer.Infrastructure/EGM.md](./DataTransfer.Infrastructure/EGM.md) - Multi-provider `DataTransferDbContext` (`"datatransfer"` schema), `DataExchangeOrchestrator` & `DataExchangeMappingHelper`, hosted `DataTransferImmediateWorker`, 3 `IAutoRegisteredJob` workers, 3-TX receipts, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"datatransfer"` schema via `DataTransferDbContext` (`SqlServerDataTransferDbContext`, `OracleDataTransferDbContext`, `PostgreSqlDataTransferDbContext`) with `IncludeOutboxInMigrations = true`, `ApplyTenantFilters(modelBuilder)`, and `ApplyRowSecurityFilters(modelBuilder)` (6 mapped entities total, 6/6 RLS-protected).
  - **`HybridStrict` (3, nullable `Guid? TenantId`)**: `DataTransferJob` (`data_transfer_jobs`), `SavedMappingPreset` (`saved_mapping_presets`), `ExternalLegacyKeyMap` (`external_legacy_key_maps`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Provider-Driven Cross-Module Exchange**: Discovers target entities and executes imports/exports solely through Core contracts (`IEntityDataExchangeProvider`, `IEntityLookupProvider`, `ICustomFieldBatchDataExchangeBridge`) with zero peer `<ProjectReference>`.
- **Export & Cooperative Cancellation Safety**: Exports enforce FLS filtering and CSV formula-injection guards; running jobs observe cooperative cancellation via `IDataTransferCancellationRegistry`.

## Global Side Effects
- Persists transfer jobs, presets, legacy key maps, and transactional outbox rows in `"datatransfer"` across SQL Server, PostgreSQL, and Oracle; runs hosted `DataTransferImmediateWorker` and schedules `DataTransferJobProcessorJob`, `DataTransferArtifactCleanupJob`, and `DataTransferSoftDeleteCleanupJob`; registers `/api/v1/data-transfer`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/DataTransfer.Application.Tests/DataTransfer.Application.Tests.csproj`
