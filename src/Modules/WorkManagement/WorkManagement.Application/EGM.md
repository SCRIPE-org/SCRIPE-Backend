# WorkManagement.Application

## Overview
AstraFlow CQRS commands, queries, validators, access guard, compile-time projections/mappings, and entity-type registry services for WorkManagement (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddWorkManagementApplication` — registers `IEntityTypeCatalog` (`WorkManagementEntityTypeCatalog`) and `IEntityExistenceChecker` (`WorkManagementEntityExistenceChecker`)
- **Abstractions (`./Abstractions/`)**: `IWorkManagementUnitOfWork`
- **Commands (`./Commands/`)**: `WorkItemCommands.cs`, `CreateWorkItemCommandHandler` / `CreateWorkItemCommandValidator`, `UpdateWorkItemCommandHandler` / `UpdateWorkItemCommandValidator`, `DeleteWorkItemCommandHandler` / `DeleteWorkItemCommandValidator`
- **Queries (`./Queries/`)**: `WorkItemQueries.cs`, `GetWorkItemsQueryHandler`, `GetWorkItemByIdQueryHandler`, `WorkItemAccessGuard`
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: `CreateWorkItemRequest`, `UpdateWorkItemRequest`, `WorkItemDto`, `WorkItemListResponse`, `WorkItemResponse`, `WorkItemMaps`, `WorkItemModel`, `WorkItemResponseModel`, `WorkItemListProjection`, `WorkItemResponseProjection`

## Invariants
- **Auto-Discovered Mappers Only**: `IObjectMappingRule` definitions in `WorkManagement.Application` are auto-discovered by `AddAstraFlowMapper`; manual registration in `DependencyInjection.cs` triggers `AFD301` duplicate-pair startup failure.
- **Guard-Enforced Retrieval**: `WorkItemAccessGuard` validates caller access scope before returning work item details or collections.
- **Zero Peer Dependencies**: `WorkManagement.Application.csproj` references only `WorkManagement.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists `WorkItem` lifecycle mutations through `IWorkManagementUnitOfWork`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/WorkManagement.Application.Tests/WorkManagement.Application.Tests.csproj`
