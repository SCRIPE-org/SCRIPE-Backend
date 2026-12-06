# Analytics.Infrastructure

## Overview
Multi-provider EF Core persistence (`analytics` schema), in-process `IAnalyticsRecorder`, 3-TX idempotency receipt integration, seeders, and PBAC/menu/feature providers for Analytics.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddAnalyticsModule(IServiceCollection, IConfiguration)` — registers `AddAnalyticsApplication`, multi-provider `AnalyticsDbContext` (`SqlServerAnalyticsDbContext`, `OracleAnalyticsDbContext`, `PostgreSqlAnalyticsDbContext`), `AddOutboxProcessing<AnalyticsDbContext>()`, `AddModuleReceiptContext<AnalyticsDbContext>("Analytics")`, `IAnalyticsUnitOfWork` -> `AnalyticsUnitOfWork`, `IAnalyticsEventRepository`, `IAnalyticsDailyMetricRepository`, `IAnalyticsRecorder` -> `AnalyticsRecorder`, `AnalyticsModuleRegistration` (`/api/v1/analytics`), `AnalyticsModuleSeeder`, `AnalyticsDevDataSeeder`, `AnalyticsPermissionProvider`, `AnalyticsMenuProvider`, `AnalyticsFeatureProvider`
- **Persistence (`./Persistence/`)**: `AnalyticsDbContext` (`ModuleName = "Analytics"`, `Schema = "analytics"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `AnalyticsUnitOfWork`, configurations (`AnalyticsEventConfiguration`, `AnalyticsDailyMetricConfiguration`), repositories (`AnalyticsEventRepository`, `AnalyticsDailyMetricRepository`), seeders
- **Recording (`./Recording/`)**: `AnalyticsRecorder` (implements `Core.Application.Abstractions.IAnalyticsRecorder` for cross-module event capture and daily metric folding)
- **Providers (`./Providers/`)**: `AnalyticsFeatureProvider` (`Analytics.Enabled`), `AnalyticsPermissionProvider`, `AnalyticsMenuProvider`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`analytics` schema, `AnalyticsDbContext`, 5/5 RLS-protected)**:
  - **`HybridStrict` (2, nullable `Guid? TenantId`)**: `AnalyticsEvent` (`analytics_events`), `AnalyticsDailyMetric` (`analytics_daily_metrics`) — RLS predicate `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` for both `USING` and `WITH CHECK`; `ApplyTenantFilters` enforces exact `TenantId == CurrentTenantId`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **No Centralized Audit/Notification DbContext**: Does not implement `IAuditDbContext` or `INotificationDbContext`; relies on Identity for centralized audit and notifications.
- **No Soft-Delete Cleanup Job**: Append-only event store omits soft-delete purge workers by design.
- **Zero Peer `<ProjectReference>`**: References only `Analytics.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and append/rollup writes in schema `"analytics"` across SQL Server, PostgreSQL, and Oracle; writes transactional outbox messages and idempotency receipts.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
