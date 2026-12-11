# DataTransfer.Infrastructure

## Overview
Multi-provider EF Core persistence (`datatransfer` schema), vertical-slice orchestration engines (`Slices/DataExchange/`, `Slices/Reporting/`, `Slices/Governance/`), bounded fair multi-worker background execution, OpenTelemetry metrics, 3-TX receipts, and PBAC/menu/feature providers.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddDataTransferModule(IServiceCollection, IConfiguration)` — binds and validates `DataTransferOptions`, registers `DataTransferMetrics`, multi-provider `DataTransferDbContext`, `AddOutboxProcessing<DataTransferDbContext>()`, `AddModuleReceiptContext<DataTransferDbContext>("DataTransfer")`, `IDataTransferUnitOfWork`, singleton hosted `DataTransferImmediateWorker` (`IDataTransferJobWakeupSignal`, `IDataTransferCancellationRegistry`), `IDataExchangeOrchestrator` (`DataExchangeOrchestrator`), `IDocumentBrandContextResolver` (`DocumentBrandContextResolver`), `IDocumentGenerationService` (`TransactionalDocumentOrchestrator`), `IReportOrchestrator` / `IReportJobRunner` (`ReportOrchestrator`), 3 `IAutoRegisteredJob` workers, `DataTransferModuleRegistration`, seeders, and providers
- **Persistence (`./Persistence/`)**: `DataTransferDbContext` (`ModuleName = "DataTransfer"`, `Schema = "datatransfer"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`, `ApplyRowSecurityFilters`), `ProviderDbContexts.cs`, `DataTransferUnitOfWork`, configurations, seeders
- **Slice 1 — DataExchange (`./Slices/DataExchange/`)**: `DataExchangeOrchestrator` partials and `DataExchangeMappingHelper` (Topology, Validation, Types with job `TimeZoneId` support and Pass-2 self-FK error/cancellation handling)
- **Slice 2 — Reporting (`./Slices/Reporting/`)**: `DocumentBrandContextResolver` (cached per-tenant, blob-first internal logo retrieval, WCAG >= 4.5:1 guard, strict non-leak white-label fallback), `TransactionalDocumentOrchestrator`, `ReportOrchestrator` (normal-RLS provider execution, sync/async threshold spill, gated download)
- **Slice 3 — Governance (`./Slices/Governance/`)**: `DataTransferImmediateWorker` (bounded fair per-tenant round-robin worker pool), `DataTransferJobProcessorJob`, `DataTransferArtifactCleanupJob`, `DataTransferSoftDeleteCleanupJob`, `DataTransferMetrics`, `DataTransferExecutionGuard`, `DataTransferSecurityHelper`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`datatransfer` schema, `DataTransferDbContext`, 6/6 RLS-protected)**:
  - **`HybridStrict` (3, nullable `Guid? TenantId`)**: `DataTransferJob` (`data_transfer_jobs`), `ExternalLegacyKeyMap` (`external_legacy_key_maps`), `SavedMappingPreset` (`saved_mapping_presets`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Zero Circular DI & Zero Peer `<ProjectReference>`**: References only `DataTransfer.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and job state writes in `"datatransfer"` across SQL Server, PostgreSQL, and Oracle; runs bounded fair `DataTransferImmediateWorker` and purges expired staging/export/report/DSR/rejected artifacts via `DataTransferArtifactCleanupJob` and `IArtifactStorageService`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
