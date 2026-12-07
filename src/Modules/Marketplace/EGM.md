# Marketplace Blueprint

## System Overview
Sovereign developer app marketplace module (`net10.0`) covering developer profiles, app catalog listings, categories, pricing models, submission & security review workflows, tenant purchases, user reviews/replies, commission settings, install analytics, and developer payouts. Currently business-deferred in runtime registration (module menu/permission/feature/route providers commented out in DI while persistence, schema parity, and background jobs remain maintained).

## Subdirectories & System Boundaries
- **Marketplace.Domain**: [./Marketplace.Domain/EGM.md](./Marketplace.Domain/EGM.md) - Domain entities (`DeveloperProfile`, `AppListing`, `AppCategory`, `AppCategoryMapping`, `AppScreenshot`, `AppPricing`, `AppSubmission`, `AppReviewTask`, `AppReview`, `AppReviewReply`, `AppPurchase`, `DeveloperPayout`, `MarketplaceCommissionSettings`, `AppInstallCount`), lifecycle enums, `CommissionMath`, domain events, repository interfaces, and specifications.
- **Marketplace.Application**: [./Marketplace.Application/EGM.md](./Marketplace.Application/EGM.md) - AstraFlow CQRS commands/queries, `AppListingOwnershipGuard`, `PayoutSettlementExecutor`, `MarketplaceCommissionRateResolver`, `ISecurityScanService`, `MarketplaceWebhookEventCatalog`, `MarketplaceEntityTypeCatalog`, and `MarketplaceEntityExistenceChecker`.
- **Marketplace.Infrastructure**: [./Marketplace.Infrastructure/EGM.md](./Marketplace.Infrastructure/EGM.md) - Multi-provider `MarketplaceDbContext` (`"marketplace"` schema), `ManifestSecurityScanner`, 3-TX receipt registration (`AddModuleReceiptContext<MarketplaceDbContext>("Marketplace")`), `MarketplaceModuleSeeder`, deferred providers (`MarketplacePermissionProvider`, `MarketplaceMenuProvider`, `MarketplaceFeatureProvider`), and 4 `IAutoRegisteredJob` workers.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"marketplace"` schema via `MarketplaceDbContext` (`SqlServerMarketplaceDbContext`, `OracleMarketplaceDbContext`, `PostgreSqlMarketplaceDbContext`, 17 mapped entities across all 3 providers, 17/17 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (3)**: `AppPurchase` (`app_purchases`), `AppReview` (`app_reviews`), `DeveloperProfile` (`developer_profiles`) — non-nullable `Guid TenantId`.
- **`ChildParentScoped` (9)**:
  - *Published-readable storefront catalog (writes fenced to owning `DeveloperProfile` tenant or platform, `AllowPlatformScope = true`)*: `AppListing` (`app_listings`, FK `DeveloperProfileId` -> `DeveloperProfile`, `PublicReadFlagClrName = "IsPublished"`), plus 4 child tables inheriting published readability (`InheritParentGlobalRead = true`, via `AppListing` -> `DeveloperProfile`): `AppPricing` (`app_pricings`), `AppScreenshot` (`app_screenshots`), `AppInstallCount` (`app_install_counts`), `AppCategoryMapping` (`app_category_mappings`).
  - *Private developer/moderation & review child tables*: `DeveloperPayout` (`developer_payouts` -> `DeveloperProfileId`), `AppSubmission` (`app_submissions` -> `AppListing` -> `DeveloperProfile`, `InheritParentGlobalRead = false`, `AllowPlatformScope = true`), `AppReviewTask` (`app_review_tasks` -> `AppSubmission` -> `AppListing` -> `DeveloperProfile`, `InheritParentGlobalRead = false`, `AllowPlatformScope = true`), `AppReviewReply` (`app_review_replies` -> `AppReviewId` -> `AppReview`).
- **`PlatformGlobalWriteFenced` (2)**: `AppCategory` (`app_categories`), `MarketplaceCommissionSettings` (`marketplace_commission_settings`) — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).

## Global Invariants
- **Business-Deferred Exposure Gate**: `MarketplaceModuleRegistration`, `MarketplacePermissionProvider`, `MarketplaceMenuProvider`, `MarketplaceFeatureProvider`, and `MarketplaceDevDataSeeder` stay disabled in `Marketplace.Infrastructure/DependencyInjection.cs` until the module is commercially un-deferred, while `MarketplaceModuleSeeder` keeps migrations aligned across all 3 providers.
- **Developer Ownership & Commission Precision**: Listing mutations enforce `AppListingOwnershipGuard`; revenue splits and developer payouts are calculated deterministically via `CommissionMath` and `MarketplaceCommissionRateResolver` and settled via `PayoutSettlementExecutor`.
- **Zero Peer `<ProjectReference>`**: Marketplace integrates exclusively via Core contracts (`IWebhookEventCatalog`, `IEntityTypeCatalog`, `IEntityExistenceChecker`, `IAutoRegisteredJob`).

## Global Side Effects
- Persists to `"marketplace"` schema tables and transactional outbox across SQL Server, PostgreSQL, and Oracle; scans submission manifests via `ManifestSecurityScanner`; schedules 4 `IAutoRegisteredJob` workers (`PayoutBatchJob`, `InstallCountAggregationJob`, `StaleSubmissionReminderJob`, `MarketplaceSoftDeleteCleanupJob`).

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Marketplace.Application.Tests/Marketplace.Application.Tests.csproj`
