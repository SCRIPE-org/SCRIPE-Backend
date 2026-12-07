# Marketplace.Application

## Overview
AstraFlow CQRS commands, queries, ownership guards, payout settlement orchestration, security scanning port, and event/entity catalogs for Marketplace (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddMarketplaceApplication` — registers `IWebhookEventCatalog` (`MarketplaceWebhookEventCatalog`), `IEntityTypeCatalog` (`MarketplaceEntityTypeCatalog`), and `IEntityExistenceChecker` (`MarketplaceEntityExistenceChecker`)
- **Abstractions (`./Abstractions/`)**: `IMarketplaceUnitOfWork`, `ISecurityScanService`
- **Commands (`./Commands/`)**: `MarketplaceCommands.cs` & `MarketplaceCommandHandlers.cs`, `AppListingOwnershipGuard`, `ProcessPayoutCommand` / `ProcessPayoutCommandHandler`, `RetryFailedPayoutCommand` / `RetryFailedPayoutCommandHandler`, `PayoutSettlementExecutor`, plus dedicated FluentValidation validators (`CreateAppListingCommandValidator`, `PublishAppListingCommandValidator`, `ApproveSubmissionCommandValidator`, `RejectSubmissionCommandValidator`, `RequestRevisionsCommandValidator`, `PurchaseAppCommandValidator`, `ProcessPayoutCommandValidator`, `RetryFailedPayoutCommandValidator`, `SetAppPricingCommandValidator`, `RegisterDeveloperProfileCommandValidator`, etc.)
- **Queries (`./Queries/`)**: `MarketplaceQueries.cs`, `MarketplaceQueryHandlers.cs`, `GetMarketplaceCommissionSettingsQuery`
- **Services, Events, DTOs & Validators (`./Services/`, `./Events/`, `./DTOs/`, `./Validators/`)**: `MarketplaceCommissionRateResolver`, `MarketplaceEntityExistenceChecker`, `MarketplaceEventHandlers.cs`, `MarketplaceDTOs.cs`, `MarketplaceValidators.cs`

## Invariants
- **Ownership & Security Review Gate**: Developer mutations on listings, pricing, and submissions verify caller ownership via `AppListingOwnershipGuard`; submission approval gates on `ISecurityScanService` manifest inspection before publication.
- **Idempotent Payout Settlement**: `PayoutSettlementExecutor`, `ProcessPayoutCommandHandler`, and `RetryFailedPayoutCommandHandler` compute rates through `MarketplaceCommissionRateResolver` and guard payout state transitions against double settlement.
- **Zero Peer Dependencies**: `Marketplace.Application.csproj` references only `Marketplace.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Persists marketplace state transitions through `IMarketplaceUnitOfWork` and emits domain/webhook events cataloged in `MarketplaceWebhookEventCatalog`.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Marketplace.Application.Tests/Marketplace.Application.Tests.csproj`
