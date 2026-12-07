# Media Blueprint

## System Overview
Sovereign media asset library, chunked upload session management, scoped download session issuance, folder hierarchy, access grants, storage quota metering, and cross-module file ownership verification (`net10.0`).

## Subdirectories & System Boundaries
- **Media.Domain**: [./Media.Domain/EGM.md](./Media.Domain/EGM.md) - Domain entities (`MediaFile`, `MediaFolder`, `MediaAccessGrant`, `Medias`), `IMediasRepository`, and `MediasSearchSpec`.
- **Media.Application**: [./Media.Application/EGM.md](./Media.Application/EGM.md) - AstraFlow CQRS commands/queries for chunked upload sessions (`StartUploadSessionCommand`, `UploadChunkCommand`), download sessions (`DownloadQueries.cs`), media CRUD, `IMediaStorageUsageReader`, `MediaFilePathNormalizer`, `MediaEntityTypeCatalog`, and `MediaEntityExistenceChecker`.
- **Media.Infrastructure**: [./Media.Infrastructure/EGM.md](./Media.Infrastructure/EGM.md) - Multi-provider `MediaDbContext` (`"media"` schema), cross-module ports (`MediaFileRegistrar` -> `IMediaFileRegistrar`, `MediaFileOwnershipReader` -> `IMediaFileOwnershipReader`), `MediaStorageUsageReader`, 3-TX receipt registration (`AddModuleReceiptContext<MediaDbContext>("Media")`), PBAC/menu/feature providers, and 2 `IAutoRegisteredJob` cleanup workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"media"` schema via `MediaDbContext` (`SqlServerMediaDbContext`, `OracleMediaDbContext`, `PostgreSqlMediaDbContext`, 7 mapped entities across all 3 providers, 7/7 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (2)**: `MediaAccessGrant` (`media_access_grants`), `MediaFolder` (`media_folders`) — non-nullable `Guid TenantId`.
- **`HybridStrict` (1)**: `Medias` (`medias`) — nullable `Guid? TenantId` enforcing strict platform (`tenant_id IS NULL`) vs. tenant (`tenant_id = current_tenant_id`) separation.
- **`HybridGlobalInheritedRead` (1)**: `MediaFile` (`media_files`) — `SELECT` allows caller tenant + `tenant_id IS NULL` platform branding assets; writes strictly enforce caller tenant scope (tenants cannot mutate global media).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth / Public Lookup Surface**: `media.media_files` is read during anonymous custom-domain branding resolution (`DownloadSessionUrlResolver` via `CustomizationController`) and token-authenticated public media session downloads (`DownloadsController`) under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Global Invariants
- **Scoped Cross-Module Ownership Ports**: `MediaFileRegistrar` (`IMediaFileRegistrar`) and `MediaFileOwnershipReader` (`IMediaFileOwnershipReader`) MUST remain `Scoped` so every ownership verification inherits the active request's ambient `MediaDbContext` tenant filter and DB-RLS context.
- **Path Normalization & Safe Staging**: Upload paths are normalized through `MediaFilePathNormalizer`; abandoned chunk uploads are purged by `MediaTempStagingCleanupJob`.
- **Zero Peer `<ProjectReference>`**: Peer modules (Identity, Communication, Host/API) register and verify media solely via Core abstractions (`IMediaFileRegistrar`, `IMediaFileOwnershipReader`).

## Global Side Effects
- Persists to `"media"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; manages staged upload chunks and storage artifacts; registers `/api/v1/medias`; runs `MediaSoftDeleteCleanupJob` and `MediaTempStagingCleanupJob`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Media.Application.Tests/Media.Application.Tests.csproj`
