# DataTransfer.Domain

## Overview
Domain entities, lifecycle enums, and completion domain event for SCRIPE DataTransfer (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `DataTransferJob`, `SavedMappingPreset`, `ExternalLegacyKeyMap`
- **Enums (`./Enums/`)**: `DataTransferEnums.cs`
- **Events (`./Events/`)**: `DataExchangeJobCompletedEvent`

## Invariants
- **Hybrid Platform/Tenant Ownership**: All 3 domain entities (`DataTransferJob`, `SavedMappingPreset`, `ExternalLegacyKeyMap`) carry nullable `Guid? TenantId` (`HybridStrict`) so both platform and tenant jobs/presets stay strictly isolated.
- **Idempotent Legacy Key Mapping**: `ExternalLegacyKeyMap` binds external source identifiers to resolved SCRIPE entity IDs to prevent duplicate imports across multi-sheet and repeat batches.
- **Zero Peer Dependencies**: `DataTransfer.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and events persisted by `DataTransferDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/DataTransfer.Application.Tests/DataTransfer.Application.Tests.csproj`
