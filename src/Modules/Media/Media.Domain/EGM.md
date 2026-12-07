# Media.Domain

## Overview
Domain entities, repository interface, and search specification for tenant/platform media files, folders, and access grants (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `MediaFile`, `MediaFolder`, `MediaAccessGrant`, `Medias`
- **Interfaces (`./Interfaces/`)**: `IMediasRepository`
- **Specifications (`./Specifications/`)**: `MediasSearchSpec`

## Invariants
- **Hybrid vs. Strict Tenancy Split**: `MediaFolder` and `MediaAccessGrant` require non-nullable `Guid TenantId` (`StrictTenant`), `Medias` uses `HybridStrict`, and `MediaFile` uses `HybridGlobalInheritedRead` so platform-level branding assets (`TenantId IS NULL`) are readable across tenants while writes remain strictly tenant-fenced.
- **Zero Peer Dependencies**: `Media.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and specification persisted by `MediaDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Media.Application.Tests/Media.Application.Tests.csproj`
