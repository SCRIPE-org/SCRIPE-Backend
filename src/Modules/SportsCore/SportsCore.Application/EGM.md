# SportsCore.Application

## Overview
CQRS queries, handlers, and entity existence/type catalog registrations for the SportsCore Shared Kernel (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddSportsCoreApplication` (registers `IEntityTypeCatalog` -> `SportsCoreEntityTypeCatalog`, `IEntityExistenceChecker` -> `SportsCoreEntityExistenceChecker`)
- **Queries (`./Queries/SportsQueries.cs`, `./Queries/SportsQueryHandlers.cs`)**: `GetSportsQuery(bool ActiveOnly = true)`, `GetDisciplinesBySportQuery(Guid SportId, bool ActiveOnly = true)`, `GetSportByIdQuery(Guid SportId)` — all implementing `IQuery<Result<...>>` and `IRequireFeature`
- **Services (`./Services/`)**: `SportsCoreEntityExistenceChecker`, `SportsCoreEntityTypeCatalog`

## Invariants
- **Independent Feature Gate**: All SportsCore queries declare `RequiredFeatureName => "SportsCore.Enabled"`, keeping canonical sports lookup independent of `Academy.Enabled`.
- **Non-Throwing Query Outcomes**: All query handlers return `Result<T>` (`Core.Application.Common`).
- **Strict Clean Boundary**: `SportsCore.Application.csproj` references only `SportsCore.Domain` and `Core.Application`.

## Side Effects
- None (read-only query handlers and singleton catalog registration).

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
