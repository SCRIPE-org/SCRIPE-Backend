# Integrations.Infrastructure

## Overview
Multi-provider EF Core persistence (`integrations` schema), webhook repository implementation, 3-TX idempotency receipt registration, PBAC/menu/feature providers, seeders, and API key background jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddIntegrationsModule(IServiceCollection, IConfiguration)` — registers `AddIntegrationsApplication`, multi-provider `IntegrationsDbContext` (`SqlServerIntegrationsDbContext`, `OracleIntegrationsDbContext`, `PostgreSqlIntegrationsDbContext`), `AddOutboxProcessing<IntegrationsDbContext>()`, `AddModuleReceiptContext<IntegrationsDbContext>("Integrations")`, `IIntegrationsUnitOfWork`, `IIntegrationRepository`, `IWebhookRepository` (`WebhookRepository`), generic `IRepository<,>` for `ApiKey`, `ApiKeyUsageLog`, `ApiKeyDailyStats`, `ApiKeyScopeChangeLog`, 5 `IAutoRegisteredJob` workers, `IntegrationsModuleRegistration` (`/api/v1/integrations`), `IntegrationsModuleSeeder`, `IntegrationsDevDataSeeder`, `IntegrationsPermissionProvider`, `IntegrationsMenuProvider`, `IntegrationsFeatureProvider`
- **Persistence (`./Persistence/`)**: `IntegrationsDbContext` (schema `"integrations"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `IntegrationsUnitOfWork`, `ProviderDbContexts.cs`, EF configurations (`ApiKeyConfiguration`, `ApiKeyUsageLogConfiguration`, `ApiKeyDailyStatsConfiguration`, `ApiKeyScopeChangeLogConfiguration`, `IntegrationConfiguration`, `WebhookSubscriptionConfiguration`, `WebhookDeliveryLogConfiguration`), `IntegrationRepository`, `WebhookRepository`
- **Providers & Background Jobs (`./Providers/`, `./BackgroundJobs/`)**: `IntegrationsPermissionProvider`, `IntegrationsMenuProvider`, `IntegrationsFeatureProvider`; `ApiKeyStatsAggregatorJob`, `ApiKeyUsageLogCleanupJob`, `ApiKeyQuotaResetJob`, `ApiKeyQuotaAlertJob`, `IntegrationsSoftDeleteCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"integrations"` schema via `IntegrationsDbContext` (10 entities across PG/SQL/Oracle, 10/10 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (4, non-nullable `Guid TenantId`)**: `api_keys`, `api_key_usage_logs` (denormalized `TenantId`), `api_key_daily_stats` (denormalized `TenantId`), `api_key_scope_change_logs` (denormalized `TenantId`).
- **`HybridStrict` (2, nullable `Guid? TenantId`)**: `webhook_subscriptions` and `webhook_delivery_logs` (denormalized owning-subscription `TenantId` alongside subject `EventTenantId`, paired with `HasQueryFilter` on `log.Subscription.TenantId`).
- **`PlatformGlobalWriteFenced` (1)**: `integrations` (skeleton catalog entity without `TenantId`: globally readable, writes fenced to platform scope or explicit elevation).
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth Lookup**: `ApiKeyUsageMiddleware` reads `integrations.api_keys` and writes `api_key_usage_logs` / `api_key_daily_stats` prior to JWT auth under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Invariants
- **Explicit Webhook Log Ownership Filter**: `IntegrationsDbContext.OnModelCreating` enforces exact owner matching (`(CurrentTenantId == null && log.Subscription.TenantId == null) || (CurrentTenantId != null && log.Subscription.TenantId == CurrentTenantId)`) paired with denormalized DB-RLS `TenantId` so tenant callers never leak platform webhook logs.
- **Centralized Audit & Notification Boundary**: `IntegrationsDbContext` does NOT implement `IAuditDbContext` or `INotificationDbContext`.
- **Zero Peer `<ProjectReference>`**: `Integrations.Infrastructure.csproj` references only `Integrations.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD operations in `"integrations"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox messages; runs 5 scheduled API key telemetry, quota, and cleanup jobs.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Integrations.Application.Tests/Integrations.Application.Tests.csproj`
