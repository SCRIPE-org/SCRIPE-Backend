# CatalogPricing.Application

## Overview
AstraFlow CQRS commands, queries, operational scope guard, and price snapshot capture services for CatalogPricing (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddCatalogPricingApplication` (registers `PriceSnapshotCaptureService` as both `IPriceSnapshotCaptureService` and `IPriceSnapshotFinanceReader`, `CatalogPricingOperationalScopeGuard`, `CatalogPricingEntityTypeCatalog` as `IEntityTypeCatalog`, and `CatalogPricingEntityExistenceChecker` as `IEntityExistenceChecker`), `GetAssembly()`
- **Abstractions (`./Abstractions/`)**: `ICatalogPricingUnitOfWork`
- **Authorization (`./Authorization/`)**: `CatalogPricingOperationalScopeGuard` (primary OrganizationCore `BranchId`/`SiteId`/`DepartmentId`, optional Venue `IFacilityResourceProfileReader?`, fail-closed null scope unless `HasTenantWideScopeAsync`)
- **Commands (`./Commands/`)**: `CreateOfferingCommand`, `PublishOfferingCommand`, `CalculatePriceQuoteCommand`, `OverridePriceQuoteCommand`, `ConfigureResourceRentalPriceCommand`, `CreateTaxCategoryCommand`
- **Queries (`./Queries/`)**: `GetOfferingsQuery`, `GetOfferingByIdQuery`, `GetPriceQuotesQuery`, `GetPriceQuoteByIdQuery`, `GetResourceRentalPriceConfigurationQuery`, `GetTaxCategoriesQuery`
- **Services (`./Services/`)**: `PriceSnapshotCaptureService`, `CatalogPricingEntityExistenceChecker`
- **Entity Catalog (`./CatalogPricingEntityTypeCatalog.cs`)**: Registers `catalog-pricing.offering`, `catalog-pricing.price-quote`, and `catalog-pricing.price-snapshot` in `IEntityTypeRegistry`
- **DTOs (`./DTOs/`)**: 13 request/response contracts for quotes, overrides, resource rental pricing, and tax categories

## Invariants
- **Feature & Operational Scope Gating**: Commands and queries enforce `CatalogPricing.Enabled` (`CatalogPricing.DynamicRules.Enabled`, `CatalogPricing.TaxesDiscounts.Enabled`) and operational branch/scope rules via `CatalogPricingOperationalScopeGuard`.
- **Snapshot Immutability for Finance**: `PriceSnapshotCaptureService` freezes evaluated quote lines into `PriceSnapshot` / `PriceSnapshotLine` records consumed read-only by Finance via `IPriceSnapshotFinanceReader`.
- **Zero Peer Dependencies**: References only `CatalogPricing.Domain` and `Core.Application`.

## Side Effects
- Commits quote calculations, overrides, rental pricing configs, tax categories, and immutable price snapshots via `ICatalogPricingUnitOfWork`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/CatalogPricing.Application.Tests/CatalogPricing.Application.Tests.csproj`
