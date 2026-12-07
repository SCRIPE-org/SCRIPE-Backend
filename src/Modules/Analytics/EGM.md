# Analytics Blueprint

## System Overview
Sovereign append-only telemetry and operational metrics module (`net10.0`) recording tenant- and platform-scoped analytics events and folding them into daily operational projections via `IAnalyticsRecorder`.

## Subdirectories & System Boundaries
- **Analytics.Domain**: [./Analytics.Domain/EGM.md](./Analytics.Domain/EGM.md) - Append-only `AnalyticsEvent` and `AnalyticsDailyMetric` entities plus repository contracts (`IAnalyticsEventRepository`, `IAnalyticsDailyMetricRepository`).
- **Analytics.Application**: [./Analytics.Application/EGM.md](./Analytics.Application/EGM.md) - AstraFlow CQRS command/query handlers (`TrackEventCommandHandler`, `GetAnalyticsEventsQueryHandler`, `GetDailyMetricsQueryHandler`), FluentValidation validator, compile-time mappings, and `IAnalyticsUnitOfWork`.
- **Analytics.Infrastructure**: [./Analytics.Infrastructure/EGM.md](./Analytics.Infrastructure/EGM.md) - Multi-provider `AnalyticsDbContext` (`"analytics"` schema), `AnalyticsRecorder` (`IAnalyticsRecorder`), 3-TX receipt registration (`AddModuleReceiptContext<AnalyticsDbContext>("Analytics")`), and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"analytics"` schema via `AnalyticsDbContext` (`SqlServerAnalyticsDbContext`, `OracleAnalyticsDbContext`, `PostgreSqlAnalyticsDbContext`) with `ApplyTenantFilters(modelBuilder)` and `IncludeOutboxInMigrations = true` (5 mapped entities total, 5/5 RLS-protected).
  - **`HybridStrict` (2, nullable `Guid? TenantId`)**: `AnalyticsEvent` (`analytics_events`), `AnalyticsDailyMetric` (`analytics_daily_metrics`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` for both read and write.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Append-Only Event Store**: Events are immutable facts folded into daily metrics; intentionally has no soft-delete cleanup background job.
- **Zero Peer `<ProjectReference>`**: Peer modules record events strictly through `Core.Application.Abstractions.IAnalyticsRecorder`.

## Global Side Effects
- Persists append-only events, daily metric rollups, and transactional outbox records to `"analytics"` across SQL Server, PostgreSQL, and Oracle; registers `/api/v1/analytics` and `Analytics.Enabled`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Analytics.Application.Tests/Analytics.Application.Tests.csproj`
