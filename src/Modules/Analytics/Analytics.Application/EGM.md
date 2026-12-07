# Analytics.Application

## Overview
AstraFlow CQRS event ingestion, analytics query handlers, validators, and compile-time DTO mappings for the Analytics module (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddAnalyticsApplication`, `GetAssembly()` (AstraFlow mediator and validator scanning)
- **Abstractions (`./Abstractions/`)**: `IAnalyticsUnitOfWork`
- **Commands (`./Commands/Events/`)**: `TrackEventCommand`, `TrackEventCommandHandler`, `TrackEventCommandValidator`
- **Queries (`./Queries/`)**: `AnalyticsQueries.cs`, `GetAnalyticsEventsQueryHandler`, `GetDailyMetricsQueryHandler`
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: `AnalyticsEventResponse`, `AnalyticsDailyMetricResponse`, `AnalyticsEventDto`, `AnalyticsEventModel`, `AnalyticsEventMaps`

## Invariants
- **Feature & Permission Gating**: Endpoints and queries gate on `Analytics.Enabled` and Analytics PBAC permissions.
- **Zero Peer Dependencies**: `Analytics.Application.csproj` references only `Analytics.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists tracked events and daily rollups through `IAnalyticsUnitOfWork` and `IAnalyticsEventRepository` / `IAnalyticsDailyMetricRepository`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Analytics.Application.Tests/Analytics.Application.Tests.csproj`
