# Integrations Blueprint

## System Overview
Sovereign API key lifecycle, usage metering, quota alerting, webhook subscription/delivery storage, and third-party integration management module (`net10.0`).

## Subdirectories & System Boundaries
- **Integrations.Domain**: [./Integrations.Domain/EGM.md](./Integrations.Domain/EGM.md) - Domain entities (`ApiKey`, `ApiKeyUsageLog`, `ApiKeyDailyStats`, `ApiKeyScopeChangeLog`, `Integration`), `IIntegrationRepository`, and `IntegrationSearchSpec`.
- **Integrations.Application**: [./Integrations.Application/EGM.md](./Integrations.Application/EGM.md) - AstraFlow CQRS commands/queries for API key creation/rotation/revocation/telemetry and integration CRUD, `IIntegrationsUnitOfWork`, `IntegrationsEntityTypeCatalog`, and `IntegrationsEntityExistenceChecker`.
- **Integrations.Infrastructure**: [./Integrations.Infrastructure/EGM.md](./Integrations.Infrastructure/EGM.md) - Multi-provider `IntegrationsDbContext` (`"integrations"` schema), `WebhookRepository` (`Core.Domain.Abstractions.IWebhookRepository`), 3-TX receipt registration (`AddModuleReceiptContext<IntegrationsDbContext>("Integrations")`), PBAC/menu/feature providers, and 5 `IAutoRegisteredJob` workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"integrations"` schema via `IntegrationsDbContext` (`SqlServerIntegrationsDbContext`, `OracleIntegrationsDbContext`, `PostgreSqlIntegrationsDbContext`, 10 mapped entities across all 3 providers, 10/10 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (4, non-nullable `Guid TenantId`)**: `ApiKey` (`api_keys`), `ApiKeyUsageLog` (`api_key_usage_logs`, denormalized `TenantId`), `ApiKeyDailyStats` (`api_key_daily_stats`, denormalized `TenantId`), `ApiKeyScopeChangeLog` (`api_key_scope_change_logs`, denormalized `TenantId`).
- **`HybridStrict` (2, nullable `Guid? TenantId`)**: `WebhookSubscription` (`webhook_subscriptions`, `Core.Domain.Entities.WebhookSubscription`) and `WebhookDeliveryLog` (`webhook_delivery_logs`, denormalized owning-subscription `TenantId` alongside subject `Guid? EventTenantId` and EF owning-subscription filter).
- **`PlatformGlobalWriteFenced` (1)**: `Integration` (`integrations`, skeleton catalog entity without `TenantId`: globally readable on `SELECT`, writes fenced to platform scope or explicit elevation).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Pre-Auth Lookup Surface**: `ApiKeyUsageMiddleware` resolves inbound API keys against `integrations.api_keys` and writes telemetry to `api_key_usage_logs`/`api_key_daily_stats` before JWT tenant context exists via explicit `IRlsElevationScope` (`PreAuthLookup`).

## Global Invariants
- **Owning-Tenant vs. Subject-Tenant Separation on Webhooks**: `WebhookDeliveryLog` distinguishes the subscription owner (`TenantId` / `Subscription.TenantId`) from `EventTenantId` (the subject tenant an event describes) so tenant callers never view platform-owned delivery logs for events mentioning their tenant.
- **Zero Peer `<ProjectReference>`**: Integrations consumes and implements Core abstractions (`IWebhookRepository`, `IEntityTypeCatalog`, `IEntityExistenceChecker`) with zero direct references to peer modules; audit logs and notifications stay centralized in Identity.
- **Automated Metering & Retention**: API key usage stats, daily quota resets, alert thresholds, log cleanup, and soft-delete purging execute via `IAutoRegisteredJob` workers.

## Global Side Effects
- Persists to `"integrations"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; registers `/api/v1/integrations`; schedules 5 `IAutoRegisteredJob` workers (`ApiKeyStatsAggregatorJob`, `ApiKeyUsageLogCleanupJob`, `ApiKeyQuotaResetJob`, `ApiKeyQuotaAlertJob`, `IntegrationsSoftDeleteCleanupJob`).

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Integrations.Application.Tests/Integrations.Application.Tests.csproj`
