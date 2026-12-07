# Marketplace.Infrastructure

## Overview
Multi-provider EF Core persistence (`marketplace` schema), manifest security scanner, 3-TX idempotency receipt registration, deferred PBAC/menu/feature providers, and background batch jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddMarketplaceModule(IServiceCollection, IConfiguration)` — registers `AddMarketplaceApplication`, multi-provider `MarketplaceDbContext` (`SqlServerMarketplaceDbContext`, `OracleMarketplaceDbContext`, `PostgreSqlMarketplaceDbContext`), `AddOutboxProcessing<MarketplaceDbContext>()`, `AddModuleReceiptContext<MarketplaceDbContext>("Marketplace")`, `IMarketplaceUnitOfWork`, 10 repository implementations, `MarketplaceCommissionRateResolver`, `ISecurityScanService` (`ManifestSecurityScanner`), 4 `IAutoRegisteredJob` workers, and `MarketplaceModuleSeeder` (note: `MarketplaceModuleRegistration`, `MarketplacePermissionProvider`, `MarketplaceMenuProvider`, `MarketplaceFeatureProvider`, and `MarketplaceDevDataSeeder` are intentionally commented out while business-deferred)
- **Persistence (`./Persistence/`)**: `MarketplaceDbContext` (schema `"marketplace"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `MarketplaceUnitOfWork`, `ProviderDbContexts.cs`, 14 entity configurations, and 10 repositories under `./Persistence/`
- **Services, Providers & Jobs (`./Services/`, `./Providers/`, `./BackgroundJobs/`)**: `ManifestSecurityScanner`; deferred `MarketplacePermissionProvider`, `MarketplaceMenuProvider`, `MarketplaceFeatureProvider`; `MarketplaceSoftDeleteCleanupJob`, `PayoutBatchJob`, `InstallCountAggregationJob`, `StaleSubmissionReminderJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"marketplace"` schema via `MarketplaceDbContext` (17 entities across PG/SQL/Oracle, 17/17 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (3)**: `app_purchases`, `app_reviews`, `developer_profiles` (`Guid TenantId`).
- **`ChildParentScoped` (9)**:
  - *Storefront-readable when published (`AllowPlatformScope = true`; drafts & writes fenced to owning `DeveloperProfile` or platform)*: `app_listings` (`IsPublished`), `app_pricings`, `app_screenshots`, `app_install_counts`, `app_category_mappings` (`InheritParentGlobalRead = true`).
  - *Private developer/moderation & review child tables*: `developer_payouts` (`DeveloperProfileId`), `app_submissions` (`InheritParentGlobalRead = false`), `app_review_tasks` (`InheritParentGlobalRead = false`), `app_review_replies` (`AppReviewId`).
- **`PlatformGlobalWriteFenced` (2)**: `app_categories`, `marketplace_commission_settings`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).

## Invariants
- **Deferred Registration Safety**: Re-enabling Marketplace requires uncommenting `MarketplaceModuleRegistration`, `MarketplacePermissionProvider`, `MarketplaceMenuProvider`, `MarketplaceFeatureProvider`, and `MarketplaceDevDataSeeder` together as one atomic unit.
- **Centralized Audit & Notification Boundary**: `MarketplaceDbContext` does NOT implement `IAuditDbContext` or `INotificationDbContext`.
- **Zero Peer `<ProjectReference>`**: `Marketplace.Infrastructure.csproj` references only `Marketplace.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD mutations in `"marketplace"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox events; runs monthly payout aggregation (`PayoutBatchJob`), daily install snapshots (`InstallCountAggregationJob`), reviewer SLA reminders (`StaleSubmissionReminderJob`), and soft-delete cleanup.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Marketplace.Application.Tests/Marketplace.Application.Tests.csproj`
