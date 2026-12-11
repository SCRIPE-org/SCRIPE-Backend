# DataTransfer.Application

## Overview
Vertical-slice application contracts for DataTransfer (`net10.0`): Data Exchange (`Slices/DataExchange/`), Reporting & Document Generation (`Slices/Reporting/`), and Shared Execution & Governance (`Slices/Governance/`), plus AstraFlow compile-time mappers (`Mapping/`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddDataTransferApplication`, `GetAssembly()` (AstraFlow mediator, `[AstraGenerateMapping]` compile-time mappers, and FluentValidation auto-discovery)
- **Slice 1 — DataExchange (`./Slices/DataExchange/`)**: `IDataExchangeOrchestrator`, `DataTransferCommands.cs`, `DataTransferQueries.cs`, `DataTransferDtos.cs`, `DataTransferValidators.cs`
- **Slice 2 — Reporting (`./Slices/Reporting/`)**: `IReportOrchestrator`, `IDocumentBrandContextResolver`, `ReportingCommands.cs` (`GenerateReportCommand` with `IsResponseCacheable => false`), `ReportingQueries.cs` (`GetReportCatalogQuery`, `DownloadReportJobQuery`), `ReportingDtos.cs`, `ReportingValidators.cs`
- **Slice 3 — Governance (`./Slices/Governance/`)**: `DataTransferOptions.cs` (`DataTransferOptionsValidator`), `IDataTransferJobSignals.cs` (`IDataTransferJobWakeupSignal`, `IDataTransferCancellationRegistry`), `IDataTransferUnitOfWork.cs`
- **Mapping (`./Mapping/`)**: `DataTransferMaps.cs`, `DataTransferModels.cs`

## Invariants
- **Feature & Permission Gating**: Operations gate on `DataTransfer.Access`, `DataTransfer.Import`, `DataTransfer.Export`, and `DataTransfer.MultiSheetMigration` alongside module PBAC permissions.
- **Zero Peer Dependencies**: `DataTransfer.Application.csproj` references only `DataTransfer.Domain`, `Core.Domain`, and `Core.Application`.

## Side Effects
- Delegates job scheduling, dry-runs, chunked imports, template generation, streaming exports, and report generation to orchestrator contracts and signals `IDataTransferJobWakeupSignal` / `IDataTransferCancellationRegistry`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/DataTransfer.Application.Tests/DataTransfer.Application.Tests.csproj`
