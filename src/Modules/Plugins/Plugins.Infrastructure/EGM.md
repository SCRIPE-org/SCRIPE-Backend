# Plugins.Infrastructure

## Overview
Multi-provider EF Core persistence (`plugins` schema), Tier-1/Tier-2 plugin host and gateway runtime, SSRF-guarded HTTP clients, signed plugin token issuance, 3-TX receipts, deferred providers, and health/cleanup jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddPluginsModule(IServiceCollection, IConfiguration)` — registers `AddPluginsApplication`, multi-provider `PluginsDbContext` (`SqlServerPluginsDbContext`, `OraclePluginsDbContext`, `PostgreSqlPluginsDbContext`), `AddOutboxProcessing<PluginsDbContext>()`, `AddModuleReceiptContext<PluginsDbContext>("Plugins")`, `IPluginsUnitOfWork`, 7 repository implementations, `IPluginHost` (`Tier1PluginHost`), `IPluginGateway` (`Tier2PluginGateway`), `PluginSandbox`, `PluginLifecycleManager`, `IPluginTokenService` (`PluginTokenService`), SSRF-safe HTTP clients (`"PluginGateway"`, `"PluginHealthCheck"`), `PluginHealthCheckOptions`, 3 `IAutoRegisteredJob` workers (`PluginsSoftDeleteCleanupJob`, `PluginHealthCheckJob`, `PluginDataCleanupJob`), and `PluginsStartupSeeder` (note: `PluginsPermissionProvider`, `PluginsMenuProvider`, `PluginsFeatureProvider`, `PluginsModuleRegistration`, and `PluginsDevDataSeeder` are commented out while business-deferred)
- **Persistence (`./Persistence/`)**: `PluginsDbContext` (schema `"plugins"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `PluginsUnitOfWork`, `ProviderDbContexts.cs`, 8 entity configurations, `PluginRepositories.cs`, `PluginsStartupSeeder`, `PluginsDevDataSeeder`
- **Plugin Host & Services (`./PluginHost/`, `./Services/`)**: `Tier1PluginHost`, `Tier2PluginGateway`, `PluginSandbox`, `PluginLifecycleManager`, `PluginTokenService`
- **Providers & Jobs (`./Providers/`, `./BackgroundJobs/`)**: Deferred `PluginsPermissionProvider`, `PluginsMenuProvider`, `PluginsFeatureProvider`; `PluginHealthCheckJob`, `PluginHealthCheckOptions`, `PluginDataCleanupJob`, `PluginsSoftDeleteCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"plugins"` schema via `PluginsDbContext` (11 entities across PG/SQL/Oracle, 11/11 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (6)**: `plugin_api_keys`, `plugin_data_stores`, `plugin_execution_logs` (`PluginExecutionLogConfiguration` composes `HasQueryFilter(x => true)` with tenant filter), `plugin_installations`, `plugin_permission_grants`, `plugin_webhook_subscriptions` (`Guid TenantId`).
- **`HybridGlobalInheritedRead` (1)**: `plugin_definitions` (`DeveloperTenantId`, `Status = 4` published public read; drafts and all writes fenced to owning `DeveloperTenantId` or platform scope).
- **`ChildParentScoped` (1)**: `plugin_versions` (FK `PluginDefinitionId` -> `plugin_definitions`, `InheritParentGlobalRead = true`, `AllowPlatformScope = true`; drafts and writes fenced to owning developer or platform).
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth Lookup**: `PluginAuthController` / `ExchangePluginTokenCommandHandler` queries `plugin_api_keys`, `plugin_installations`, and `plugin_definitions` before JWT tenant resolution under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Invariants
- **SSRF Protection on All Remote Plugin Traffic**: `"PluginGateway"` and `"PluginHealthCheck"` MUST configure `SsrfSafeHttpClientHandlerFactory.Create()` as their primary handler.
- **Deferred Registration Safety**: Re-enabling Plugins requires uncommenting `PluginsPermissionProvider`, `PluginsMenuProvider`, `PluginsFeatureProvider`, `PluginsModuleRegistration`, and `PluginsDevDataSeeder` together.
- **Zero Peer `<ProjectReference>`**: `Plugins.Infrastructure.csproj` references only `Plugins.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD mutations in `"plugins"` across SQL Server, PostgreSQL, and Oracle; sends outbound HTTP calls to remote Tier-2 plugins and health endpoints; runs staggered health checks and KV/soft-delete cleanup jobs.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Plugins.Application.Tests/Plugins.Application.Tests.csproj`
