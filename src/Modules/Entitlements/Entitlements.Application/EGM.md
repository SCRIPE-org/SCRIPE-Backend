# Entitlements.Application

## Overview
AstraFlow CQRS commands/queries, unified payment webhook orchestration, edition/subscription pricing & downgrade engines, onboarding recommendation scoring, export redaction helpers, and event handlers for Entitlements (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddEntitlementsApplication` (registers `IEditionConstraintValidator`, `IDirectSignupCheckoutRecoveryService`, `IStripeWebhookHelper`, `IStripeWebhookEventProcessor`, `AssignEditionCommandHandler`, `IWebhookOrchestrator` -> `WebhookOrchestrator`, `IWebhookEventCatalog` -> `EntitlementsWebhookEventCatalog`, `IEntityTypeCatalog` -> `EntitlementsEntityTypeCatalog`, `IEntityExistenceChecker` -> `EntitlementsEntityExistenceChecker`), `GetAssembly()`
- **Abstractions (`./Abstractions/`)**: 23 interfaces (`IEntitlementsUnitOfWork`, `IWebhookOrchestrator`, `ICommissionChargeProcessor`, `IAnalyticsExportService`, `IStripeCheckoutService`, `IStripeConnectService`, `IStripePlatformService`, `IStripeCatalogSyncService`, etc.)
- **Commands & Queries (`./Commands/`, `./Queries/`)**: 310 command files and 166 query files across Features, Editions, Subscriptions, Invoices, Payments, Quotas, Overrides, Promotions, TenantPlans, UserSubscriptions, Connect/Commissions, Onboarding, Webhooks, and Revenue Analytics
- **Services, EventHandlers & Projections (`./Services/`, `./EventHandlers/`, `./Projections/`)**: `WebhookOrchestrator`, `StripeWebhookEventProcessor`, `StripeWebhookHelper`, `DirectSignupCheckoutRecoveryService`, `EditionConstraintValidator`, `EffectiveFeatureMapBuilder`, `EntitlementsTenantAccessGuard`, `InternalProtectionGuard`, `SubscriptionPricingService`, `FallbackDowngradeService`, `ConditionMatcherService`, `OnboardingRecommendationScorer`, `ConnectCommissionRateResolver`, redaction helpers (`AnalyticsExportRedactionHelper`, `InvoicePdfRedactionHelper`, `SubscriptionExportRedactionHelper`), event handlers (`InvoicePaidEventHandler`, `SubscriptionQuotaProvisioningHandler`, `UserSubscriptionPaymentEmailHandler`), and list projections (`EditionListProjection`, `FeatureListProjection`)

## Invariants
- **Unified Post-Verification Webhook Pipeline**: All payment gateways route verified events through `IWebhookOrchestrator` (`StripeWebhookEventProcessor` for Stripe) with idempotent event-log guards.
- **No Manual Mapping Registration**: `EntitlementsMappingRule` is auto-discovered by `AddAstraFlowMapper` (manual registration causes duplicate-pair startup failure).
- **Redaction & Access Safety**: Tenant access is guarded by `EntitlementsTenantAccessGuard` and `InternalProtectionGuard`; exports/PDFs redact sensitive fields via dedicated `*RedactionHelper` services.
- **Zero Peer Dependencies**: References only `Entitlements.Domain` and `Core.Application`.

## Side Effects
- Commits subscription, quota, invoice, commission, and onboarding state through `IEntitlementsUnitOfWork`; provisions quotas on subscription events (`SubscriptionQuotaProvisioningHandler`) and sends tenant-branded billing emails (`TenantBrandedEmailTheme`).

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Entitlements.Application.Tests/Entitlements.Application.Tests.csproj`
