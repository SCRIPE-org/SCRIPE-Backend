# Media.Infrastructure

## Overview
Multi-provider EF Core persistence (`media` schema), cross-module file registration and ownership reader ports, storage usage metering, 3-TX idempotency receipts, PBAC/menu/feature providers, and staging/soft-delete cleanup jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddMediaModule(IServiceCollection, IConfiguration)` — registers `AddMediaApplication`, multi-provider `MediaDbContext` (`SqlServerMediaDbContext`, `OracleMediaDbContext`, `PostgreSqlMediaDbContext`), `AddOutboxProcessing<MediaDbContext>()`, `AddModuleReceiptContext<MediaDbContext>("Media")`, `IMediaUnitOfWork`, `IMediaStorageUsageReader` (`MediaStorageUsageReader`), `IMediasRepository`, generic `IRepository<,>` for `MediaFile`, `MediaFolder`, `MediaAccessGrant`, cross-module ports `IMediaFileRegistrar` (`MediaFileRegistrar`) and `IMediaFileOwnershipReader` (`MediaFileOwnershipReader`), 2 `IAutoRegisteredJob` workers (`MediaSoftDeleteCleanupJob`, `MediaTempStagingCleanupJob`), `MediaModuleRegistration` (`/api/v1/medias`), `MediaModuleSeeder`, `MediaDevDataSeeder`, `MediaPermissionProvider`, `MediaMenuProvider`, `MediaFeatureProvider`
- **Persistence (`./Persistence/`)**: `MediaDbContext` (schema `"media"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `MediaUnitOfWork`, `ProviderDbContexts.cs`, entity configurations (`MediaFileConfiguration`, `MediaFolderConfiguration`, `MediaAccessGrantConfiguration`, `MediasConfiguration`), `MediasRepository`, `MediaStorageUsageReader`, `MediaModuleSeeder`, `MediaDevDataSeeder`
- **Services, Providers & Jobs (`./Services/`, `./Providers/`, `./BackgroundJobs/`)**: `MediaFileRegistrar`, `MediaFileOwnershipReader`; `MediaPermissionProvider`, `MediaMenuProvider`, `MediaFeatureProvider`; `MediaSoftDeleteCleanupJob`, `MediaTempStagingCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"media"` schema via `MediaDbContext` (7 entities across PG/SQL/Oracle, 7/7 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (2)**: `media_access_grants`, `media_folders` (`Guid TenantId`).
- **`HybridStrict` (1)**: `medias` (`Guid? TenantId`; strict platform-null vs. tenant match).
- **`HybridGlobalInheritedRead` (1)**: `media_files` (`Guid? TenantId`; `SELECT` allows caller tenant + `tenant_id IS NULL` platform branding media, writes strictly fenced to caller tenant).
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth / Public Lookup**: `media.media_files` lookups from unauthenticated branding resolution (`DownloadSessionUrlResolver`) and public signed download sessions (`DownloadsController`) execute under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Invariants
- **Scoped Lifetime for Ownership Verification**: `MediaFileOwnershipReader` MUST remain registered as `Scoped` (never `Singleton`) because it resolves `IRepository<MediaFile, Guid>` backed by the per-request `MediaDbContext` ambient tenant filter and DB-RLS session.
- **Centralized Audit & Notification Boundary**: `MediaDbContext` does NOT implement `IAuditDbContext` or `INotificationDbContext`.
- **Zero Peer `<ProjectReference>`**: `Media.Infrastructure.csproj` references only `Media.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD mutations in `"media"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox events; purges soft-deleted media records and orphaned chunk staging files via `MediaSoftDeleteCleanupJob` and `MediaTempStagingCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Media.Application.Tests/Media.Application.Tests.csproj`
