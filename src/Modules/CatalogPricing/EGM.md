# CatalogPricing Blueprint

## System Overview
Sovereign commercial catalog and deterministic pricing engine module (`net10.0`) owning catalog items, offerings, resource rental offerings, versioned price books, dynamic pricing rules, customer agreement rates, discount rules, tax categories, quotes with overrides, and immutable price snapshots exposed via `ICatalogPricingContract`.

## Subdirectories & System Boundaries
- **CatalogPricing.Domain**: [./CatalogPricing.Domain/EGM.md](./CatalogPricing.Domain/EGM.md) - 15 domain entities, lifecycle/pricing enums, 15 repository interfaces, and pure `PricingEngine/` (`PricingEvaluator`, `CurrencyPrecision`, `EffectiveWindow`, `PricingTraceEntry`, `StackingPolicy`).
- **CatalogPricing.Application**: [./CatalogPricing.Application/EGM.md](./CatalogPricing.Application/EGM.md) - AstraFlow CQRS offering, quote, tax, and rental pricing commands/queries, `CatalogPricingEntityTypeCatalog`, `CatalogPricingEntityExistenceChecker`, `PriceSnapshotCaptureService` (`IPriceSnapshotCaptureService`, `IPriceSnapshotFinanceReader`), and fail-closed `CatalogPricingOperationalScopeGuard`.
- **CatalogPricing.Infrastructure**: [./CatalogPricing.Infrastructure/EGM.md](./CatalogPricing.Infrastructure/EGM.md) - Multi-provider `CatalogPricingDbContext` (`"catalogpricing"` schema), `CatalogPricingContract` (`ICatalogPricingContract`), 3-TX receipts (`AddModuleReceiptContext<CatalogPricingDbContext>("CatalogPricing")`), `IAutoRegisteredJob` workers, sovereign `"catalog-pricing"` `CatalogPricingMenuProvider` (`/catalog-pricing`), and PBAC/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"catalogpricing"` schema via `CatalogPricingDbContext` (`SqlServerCatalogPricingDbContext`, `OracleCatalogPricingDbContext`, `PostgreSqlCatalogPricingDbContext`) with `ApplyTenantFilters(modelBuilder)` and `IncludeOutboxInMigrations = true` (18 mapped entities total, 18/18 RLS-protected).
  - **`HybridStrict` (15, nullable `Guid? TenantId`)**: `CatalogItem` (`catalog_items`), `Offering` (`offerings`), `ResourceRentalOffering` (`resource_rental_offerings`), `PriceBook` (`price_books`), `PriceBookVersion` (`price_book_versions`), `PriceEntry` (`price_entries`), `PricingRule` (`pricing_rules`), `CustomerAgreementRate` (`customer_agreement_rates`), `DiscountRule` (`discount_rules`), `TaxCategory` (`tax_categories`), `PriceQuote` (`price_quotes`), `PriceQuoteLine` (`price_quote_lines`), `PriceQuoteOverride` (`price_quote_overrides`), `PriceSnapshot` (`price_snapshots`), `PriceSnapshotLine` (`price_snapshot_lines`). Handlers enforce non-null `TenantId`; DB-RLS enforces `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Deterministic Pure Pricing & Immutable Snapshots**: `PricingEvaluator` performs pure, auditable calculations with explicit `PricingTraceEntry` traces and `CurrencyPrecision` rounding; committed downstream billing reads immutable `PriceSnapshot` projections via `IPriceSnapshotFinanceReader`.
- **Zero Peer `<ProjectReference>`**: Integrates with Venue, Finance, and Academy strictly through `Core.Application.Abstractions.ICatalogPricingContract`, `IPriceSnapshotCaptureService`, and `IPriceSnapshotFinanceReader`.

## Global Side Effects
- Persists catalog, price books, quotes, snapshots, and transactional outbox messages to `"catalogpricing"` across SQL Server, PostgreSQL, and Oracle; schedules `CatalogPricingSoftDeleteCleanupJob` and `PriceQuoteExpiryJob`; registers `/api/v1/catalog-pricing`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/CatalogPricing.Domain.Tests/CatalogPricing.Domain.Tests.csproj`
- Run: `dotnet test SCRIPE-Backend/tests/CatalogPricing.Application.Tests/CatalogPricing.Application.Tests.csproj`
