# CatalogPricing.Domain

## Overview
Domain entities, pricing enums, repository contracts, and pure deterministic `PricingEngine` for SCRIPE CatalogPricing (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `CatalogItem`, `Offering`, `ResourceRentalOffering`, `PriceBook`, `PriceBookVersion`, `PriceEntry`, `PricingRule`, `CustomerAgreementRate`, `DiscountRule`, `TaxCategory`, `PriceQuote`, `PriceQuoteLine`, `PriceQuoteOverride`, `PriceSnapshot`, `PriceSnapshotLine`
- **Enums (`./Entities/`)**: `CatalogItemStatus`, `OfferingStatus`, `PriceBookStatus`, `PriceBookVersionStatus`, `TaxCategoryStatus`, `PriceQuoteStatus`, `PriceQuoteLineType`, `PriceSnapshotStatus`, `PricingUnit`, `CalculationType`, `DiscountCalculationType`, `StackingPolicy`
- **Pricing Engine (`./PricingEngine/`)**: `PricingEvaluator` (`PricingEvaluator.cs`, `PricingEvaluator.Classification.cs`), `PricingRequest`, `PriceCalculation`, `PricingTier`, `PricingTraceEntry`, `PricingRejectionReason`, `EffectiveWindow`, `CurrencyPrecision`, `CandidatePriceBook`, `CandidatePricingRule`, `CandidateAgreementRate`, `CandidateDiscountRule`
- **Interfaces (`./Interfaces/`)**: 15 repository interfaces (`ICatalogItemRepository` through `IPriceSnapshotLineRepository`)

## Invariants
- **Pure Deterministic Pricing Engine**: `PricingEvaluator` has zero I/O or wall-clock dependencies; all inputs (`PricingRequest`, candidate rules/books/rates/discounts, `EffectiveWindow`) are passed explicitly and emit structured `PricingTraceEntry` and `PricingRejectionReason` diagnostics.
- **Currency & Stacking Discipline**: Monetary calculations honor `CurrencyPrecision` and explicit `StackingPolicy` / `DiscountCalculationType` rules.
- **Zero Peer Dependencies**: `CatalogPricing.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and pricing computation persisted by `CatalogPricingDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/CatalogPricing.Domain.Tests/CatalogPricing.Domain.Tests.csproj`
