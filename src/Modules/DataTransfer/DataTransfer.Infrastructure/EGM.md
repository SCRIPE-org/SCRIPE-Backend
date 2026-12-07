# DataTransfer.Infrastructure

## Overview
Multi-provider EF Core persistence (`datatransfer` schema), `DataExchangeOrchestrator` engine, immediate background channel worker, scheduled job/artifact cleanup workers, 3-TX receipts, and PBAC/menu/feature providers.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddDataTransferModule(IServiceCollection, IConfiguration)` — registers `AddDataTransferApplication`, multi-provider `DataTransferDbContext` (`SqlServerDataTransferDbContext`, `OracleDataTransferDbContext`, `PostgreSqlDataTransferDbContext`), `AddOutboxProcessing<DataTransferDbContext>()`, `AddModuleReceiptContext<DataTransferDbContext>("DataTransfer")`, `IDataTransferUnitOfWork`, singleton hosted `DataTransferImmediateWorker` (also exposed as `IDataTransferJobWakeupSignal` and `IDataTransferCancellationRegistry`), `IDataExchangeOrchestrator` -> `DataExchangeOrchestrator`, 3 `IAutoRegisteredJob` workers (`DataTransferSoftDeleteCleanupJob`, `DataTransferJobProcessorJob`, `DataTransferArtifactCleanupJob`), `DataTransferModuleRegistration` (`/api/v1/data-transfer`), seeders (`DataTransferModuleSeeder`, `DataTransferDevDataSeeder`), and providers (`DataTransferPermissionProvider`, `DataTransferFeatureProvider`, `DataTransferMenuProvider`)
- **Persistence (`./Persistence/`)**: `DataTransferDbContext` (`ModuleName = "DataTransfer"`, `Schema = "datatransfer"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`, `ApplyRowSecurityFilters`), `ProviderDbContexts.cs`, `DataTransferUnitOfWork`, configurations, seeders
- **Orchestration Services (`./Services/`)**: `DataExchangeOrchestrator` (Catalog, Discovery, DescriptorsAndGates, Inspect, DryRun, Import, MultiSheet, Execution/Sheet/Chunk/ChunkCommit, Export/ExportJob/ExportStreaming, Jobs, JobPersistence, Lifecycle, Presets, Templates) and `DataExchangeMappingHelper` (Topology, Validation, Types)
- **Background Jobs (`./BackgroundJobs/`)**: `DataTransferImmediateWorker`, `DataTransferJobProcessorJob`, `DataTransferArtifactCleanupJob`, `DataTransferSoftDeleteCleanupJob`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`datatransfer` schema, `DataTransferDbContext`, 6/6 RLS-protected)**:
  - **`HybridStrict` (3, nullable `Guid? TenantId`)**: `DataTransferJob` (`data_transfer_jobs`), `ExternalLegacyKeyMap` (`external_legacy_key_maps`), `SavedMappingPreset` (`saved_mapping_presets`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Topological Multi-Sheet & Chunked Commit Integrity**: Multi-sheet imports topologically order entity sheets (`DataExchangeMappingHelper.Topology.cs`) and commit chunks atomically with legacy-key resolution.
- **Zero Peer `<ProjectReference>`**: References only `DataTransfer.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and job state writes in `"datatransfer"` across SQL Server, PostgreSQL, and Oracle; runs hosted `DataTransferImmediateWorker` and purges expired import/export artifacts via `DataTransferArtifactCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
