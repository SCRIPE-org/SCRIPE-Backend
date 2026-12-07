# Marketplace.Domain

## Overview
Domain entities, lifecycle enums, commission calculation service, domain events, repository interfaces, and Ardalis specifications for the SCRIPE Marketplace (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `DeveloperProfile`, `AppListing`, `AppCategory`, `AppCategoryMapping`, `AppScreenshot`, `AppPricing`, `AppSubmission`, `AppReviewTask`, `AppReview`, `AppReviewReply`, `AppPurchase`, `DeveloperPayout`, `MarketplaceCommissionSettings`, `AppInstallCount`
- **Enums (`./Enums/`)**: `PayoutStatus`, `PricingModel`, `ReviewTaskStatus`, `SubmissionStatus`
- **Services (`./Services/`)**: `CommissionMath`
- **Events (`./Events/`)**: `MarketplaceEvents.cs`
- **Interfaces (`./Interfaces/`)**: `IAppCategoryRepository`, `IAppListingRepository`, `IAppPricingRepository`, `IAppPurchaseRepository`, `IAppReviewRepository`, `IAppReviewTaskRepository`, `IAppSubmissionRepository`, `IDeveloperPayoutRepository`, `IDeveloperProfileRepository`, `IMarketplaceCommissionSettingsRepository`
- **Specifications (`./Specifications/`)**: `DeveloperListingsSpec`, `ListingsByCategorySpec`, `ListingsBySearchSpec`, `PendingSubmissionsSpec`

## Invariants
- **Strict Tenant vs. Public Catalog Boundary**: `DeveloperProfile`, `AppPurchase`, and `AppReview` enforce non-nullable `Guid TenantId` (`StrictTenant`); `AppListing` (`IsPublished`) and its catalog child entities (`AppPricing`, `AppScreenshot`, `AppInstallCount`, `AppCategoryMapping`) are `ChildParentScoped` (published-readable, writes fenced to owning `DeveloperProfile` or platform); `AppCategory` and `MarketplaceCommissionSettings` are `PlatformGlobalWriteFenced`.
- **Deterministic Commission Math**: All platform commission and developer net payout amounts flow through `CommissionMath` rather than ad-hoc arithmetic.
- **Zero Peer Dependencies**: `Marketplace.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, events, and math persisted by `MarketplaceDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Marketplace.Application.Tests/Marketplace.Application.Tests.csproj`
