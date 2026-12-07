# WorkManagement.Domain

## Overview
Domain aggregate, status/priority enums, repository contract, and search specification for tenant work items (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `WorkItem`
- **Enums (`./Enums/`)**: `WorkItemStatus`, `WorkItemPriority`
- **Interfaces (`./Interfaces/`)**: `IWorkItemRepository`
- **Specifications (`./Specifications/`)**: `WorkItemSearchSpec`

## Invariants
- **Single-Aggregate Isolation**: `WorkItem` carries nullable `Guid? TenantId` (`HybridStrict`, enforced non-null by tenant handlers) and tracks status (`WorkItemStatus`) and priority (`WorkItemPriority`) lifecycles cleanly without cross-module entity links.
- **Zero Peer Dependencies**: `WorkManagement.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain model and specification persisted by `WorkManagementDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/WorkManagement.Application.Tests/WorkManagement.Application.Tests.csproj`
