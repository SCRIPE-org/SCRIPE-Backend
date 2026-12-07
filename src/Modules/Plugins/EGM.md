# Plugins Blueprint

## System Overview
Sovereign extensibility and plugin runtime module (`net10.0`) supporting Tier-1 in-process sandboxed hosts, Tier-2 remote webhook/HTTP plugin gateways, plugin definitions/versions, tenant installations, permission grants, scoped KV data stores, API keys, token exchange, execution logging, and health probing. Currently business-deferred in runtime registration (module menu/permission/feature/route providers and dev seeder commented out in DI while persistence, gateway infrastructure, and background jobs remain maintained).

## Subdirectories & System Boundaries
- **Plugins.Domain**: [./Plugins.Domain/EGM.md](./Plugins.Domain/EGM.md) - Domain entities (`PluginDefinition`, `PluginVersion`, `PluginInstallation`, `PluginPermissionGrant`, `PluginDataStore`, `PluginApiKey`, `PluginWebhookSubscription`, `PluginExecutionLog`), enums (`PluginTier`, `PluginScope`, `PluginStatus`, `InstallationStatus`), domain events, repository interfaces, and specifications.
- **Plugins.Application**: [./Plugins.Application/EGM.md](./Plugins.Application/EGM.md) - AstraFlow CQRS commands/queries for plugin catalog publication, tenant installation/activation, permission grants, KV store operations, and Tier-2 token exchange (`ExchangePluginTokenCommand`), `IPluginTokenService`, `PluginsWebhookEventCatalog`, `PluginsEntityTypeCatalog`, and `PluginsEntityExistenceChecker`.
- **Plugins.Infrastructure**: [./Plugins.Infrastructure/EGM.md](./Plugins.Infrastructure/EGM.md) - Multi-provider `PluginsDbContext` (`"plugins"` schema), plugin host/gateway (`Tier1PluginHost`, `Tier2PluginGateway`, `PluginSandbox`, `PluginLifecycleManager`), SSRF-guarded HTTP clients (`"PluginGateway"`, `"PluginHealthCheck"`), `PluginTokenService`, 3-TX receipts (`AddModuleReceiptContext<PluginsDbContext>("Plugins")`), and 3 `IAutoRegisteredJob` workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"plugins"` schema via `PluginsDbContext` (`SqlServerPluginsDbContext`, `OraclePluginsDbContext`, `PostgreSqlPluginsDbContext`, 11 mapped entities across all 3 providers, 11/11 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (6)**: `PluginApiKey` (`plugin_api_keys`), `PluginDataStore` (`plugin_data_stores`), `PluginExecutionLog` (`plugin_execution_logs`, `HasQueryFilter(x => true)` composed with tenant filter), `PluginInstallation` (`plugin_installations`), `PluginPermissionGrant` (`plugin_permission_grants`), `PluginWebhookSubscription` (`plugin_webhook_subscriptions`) — non-nullable `Guid TenantId`.
- **`HybridGlobalInheritedRead` (1)**: `PluginDefinition` (`plugin_definitions`, scoped on `DeveloperTenantId`, `AllowPlatformScope = true`, `PublicReadFlagClrName = "Status"`, `PublicReadIntValue = 4`) — first-party (`DeveloperTenantId IS NULL`) and Published (`Status = 4`) plugins are readable across tenants; drafts and all writes are strictly fenced to owning `DeveloperTenantId` or platform scope.
- **`ChildParentScoped` (1)**: `PluginVersion` (`plugin_versions`, FK `PluginDefinitionId` -> `PluginDefinition`, `AllowPlatformScope = true`, `InheritParentGlobalRead = true`) — versions of first-party or published plugins are readable; draft versions and all writes are fenced to owning `DeveloperTenantId` or platform scope.
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth Token Exchange Surface**: `PluginAuthController` / `ExchangePluginTokenCommandHandler` authenticates inbound Tier-2 plugin API keys against `plugins.plugin_api_keys`, `plugins.plugin_installations`, and `plugins.plugin_definitions` before JWT tenant resolution under explicit `IRlsElevationScope` (`PreAuthLookup`).

## Global Invariants
- **Business-Deferred Exposure Gate**: `PluginsPermissionProvider`, `PluginsMenuProvider`, `PluginsFeatureProvider`, `PluginsModuleRegistration`, and `PluginsDevDataSeeder` remain disabled in `Plugins.Infrastructure/DependencyInjection.cs` until un-deferred, while `PluginsStartupSeeder` maintains schema migration parity.
- **SSRF-Safe Remote Execution**: Both `"PluginGateway"` (30s timeout) and `"PluginHealthCheck"` (6s timeout) HTTP clients mandate `SsrfSafeHttpClientHandlerFactory.Create()` to prevent internal network probing.
- **Zero Peer `<ProjectReference>`**: Plugins integrates exclusively via Core plugin/event/entity abstractions (`IPluginHost`, `IPluginGateway`, `IWebhookEventCatalog`, `IEntityTypeCatalog`, `IEntityExistenceChecker`).

## Global Side Effects
- Persists to `"plugins"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; issues signed Tier-2 JWTs via `PluginTokenService`; performs outbound SSRF-guarded HTTP calls for gateway dispatch and health checks; schedules `PluginHealthCheckJob`, `PluginDataCleanupJob`, and `PluginsSoftDeleteCleanupJob`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Plugins.Application.Tests/Plugins.Application.Tests.csproj`
