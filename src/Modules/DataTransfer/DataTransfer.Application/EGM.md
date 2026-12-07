# DataTransfer.Application

## Overview
AstraFlow CQRS commands, queries, validators, compile-time mappings, and orchestrator/worker signaling contracts for DataTransfer (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddDataTransferApplication`, `GetAssembly()` (AstraFlow mediator, `[AstraGenerateMapping]` compile-time mappers, and FluentValidation auto-discovery)
- **Abstractions (`./Abstractions/`)**: `IDataExchangeOrchestrator`, `IDataTransferUnitOfWork`, `IDataTransferJobSignals.cs` (`IDataTransferJobWakeupSignal`, `IDataTransferCancellationRegistry`)
- **Commands & Queries (`./Commands/`, `./Queries/`)**: `DataTransferCommands.cs`, `DataTransferQueries.cs`
- **DTOs, Mapping & Validators (`./DTOs/`, `./Mapping/`, `./Validators/`)**: `DataTransferDtos.cs`, `DataTransferMaps.cs`, `DataTransferModels.cs`, `DataTransferValidators.cs`

## Invariants
- **Feature & Permission Gating**: Operations gate on `DataTransfer.Access`, `DataTransfer.Import`, and `DataTransfer.Export` alongside module PBAC permissions.
- **Zero Peer Dependencies**: `DataTransfer.Application.csproj` references only `DataTransfer.Domain`, `Core.Domain`, and `Core.Application`.

## Side Effects
- Delegates job scheduling, dry-runs, chunked imports, template generation, and streaming exports to `IDataExchangeOrchestrator` and signals `IDataTransferJobWakeupSignal` / `IDataTransferCancellationRegistry`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/DataTransfer.Application.Tests/DataTransfer.Application.Tests.csproj`
