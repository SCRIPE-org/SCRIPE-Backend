# Analytics.Domain

## Overview
Domain entities and repository contracts for SCRIPE's append-only analytics event store and daily operational metric projections (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `AnalyticsEvent`, `AnalyticsDailyMetric`
- **Interfaces (`./Interfaces/`)**: `IAnalyticsEventRepository`, `IAnalyticsDailyMetricRepository`

## Invariants
- **Append-Only Fact Semantics**: `AnalyticsEvent` captures immutable domain/operational events with nullable `Guid? TenantId` (supporting both platform-wide `null` and tenant-scoped events), aggregated into `AnalyticsDailyMetric`.
- **Zero Peer Dependencies**: `Analytics.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and repository interfaces persisted by `AnalyticsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Analytics.Application.Tests/Analytics.Application.Tests.csproj`
