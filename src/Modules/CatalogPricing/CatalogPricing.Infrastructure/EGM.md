# CatalogPricing.Infrastructure

## Overview
Multi-provider EF Core persistence (`catalogpricing` schema), `ICatalogPricingContract` implementation, 3-TX idempotency receipts, background expiry/cleanup jobs, seeders, and PBAC/menu/feature providers for CatalogPricing.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddCatalogPricingModule(IServiceCollection, IConfiguration)` — registers `AddCatalogPricingApplication`, multi-provider `CatalogPricingDbContext` (`SqlServerCatalogPricingDbContext`, `OracleCatalogPricingDbContext`, `PostgreSqlCatalogPricingDbContext`), `AddOutboxProcessing<CatalogPricingDbContext>()`, `AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing")`, `ICatalogPricingUnitOfWork`, 15 repositories, `ICatalogPricingContract` -> `CatalogPricingContract`, `IAutoRegisteredJob` workers (`CatalogPricingSoftDeleteCleanupJob`, `PriceQuoteExpiryJob`), `CatalogPricingModuleRegistration` (`/api/v1/catalog-pricing`), `CatalogPricingModuleSeeder`, `CatalogPricingDevDataSeeder`, `CatalogPricingPermissionProvider`, `CatalogPricingMenuProvider`, `CatalogPricingFeatureProvider`
- **Persistence (`./Persistence/`)**: `CatalogPricingDbContext` (`ModuleName = "CatalogPricing"`, `Schema = "catalogpricing"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `CatalogPricingUnitOfWork`, 15 repositories under `./Persistence/Repositories/`, entity configurations under `./Persistence/Configurations/`, seeders
- **Cross-Module Contract (`./Services/`)**: `CatalogPricingContract` (implements `Core.Application.Abstractions.ICatalogPricingContract`)
- **Background Jobs (`./BackgroundJobs/`)**: `CatalogPricingSoftDeleteCleanupJob`, `PriceQuoteExpiryJob`
- **Providers (`./Providers/`)**: `CatalogPricingFeatureProvider` (`CatalogPricing.Enabled`, `CatalogPricing.DynamicRules.Enabled`, `CatalogPricing.TaxesDiscounts.Enabled`), `CatalogPricingPermissionProvider`, `CatalogPricingMenuProvider` (sovereign `"catalog-pricing"` workspace `/catalog-pricing`, `/catalog-pricing/offerings`, `/catalog-pricing/quotes`)

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`catalogpricing` schema, `CatalogPricingDbContext`, 18/18 RLS-protected)**:
  - **`HybridStrict` (15, nullable `Guid? TenantId`)**: `CatalogItem` (`catalog_items`), `Offering` (`offerings`), `ResourceRentalOffering` (`resource_rental_offerings`), `PriceBook` (`price_books`), `PriceBookVersion` (`price_book_versions`), `PriceEntry` (`price_entries`), `PricingRule` (`pricing_rules`), `CustomerAgreementRate` (`customer_agreement_rates`), `DiscountRule` (`discount_rules`), `TaxCategory` (`tax_categories`), `PriceQuote` (`price_quotes`), `PriceQuoteLine` (`price_quote_lines`), `PriceQuoteOverride` (`price_quote_overrides`), `PriceSnapshot` (`price_snapshots`), `PriceSnapshotLine` (`price_snapshot_lines`) — RLS enforces `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Multi-DB & Receipt Parity**: Maintains synchronized SQL Server, PostgreSQL, and Oracle migrations with outbox and durable 3-TX receipts (`AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing")`).
- **Zero Peer `<ProjectReference>`**: References only `CatalogPricing.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and CRUD mutations in schema `"catalogpricing"` across SQL Server, PostgreSQL, and Oracle; expires stale quotes via `PriceQuoteExpiryJob` and purges soft-deleted records via `CatalogPricingSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
