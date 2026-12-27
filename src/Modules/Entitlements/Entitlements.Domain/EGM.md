# Entitlements.Domain

## Overview
Domain entities, billing/subscription/commission enums, domain events, specifications, and 42 repository contracts for SCRIPE Entitlements (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: 50 mapped entities spanning Tier-1 Licensing (`Feature`, `Edition`, `EditionCategory`, `EditionFeature`, `EditionVersion`, `EditionPrice`, `EditionPromotion`, `PromotionRedemption`, `TenantSubscription`, `TenantFeatureOverride`, `OverrideCostAdjustment`, `TrialSnapshot`, `QuotaCounter`, `QuotaReservationLease`, `TrialNotification`, `DunningNotification`, `OperationalAlert`), Billing (`Invoice`, `InvoiceLineItem`, `PaymentTransaction`, `RecurringBillingAttempt`, `StripeEventLog`, `PaymobEventLog`, `PendingSignupSession`), Tier-2 User Plans (`TenantPlan`, `TenantPlanFeature`, `TenantPlanPrice`, `TenantPlanVersion`, `TenantPlanPromotion`, `TenantFeatureDefinition`, `CustomerAccountSubscription`), Connect & Commissions (`TenantStripeAccount`, `TenantPaymentGateway`, `PlatformCommission`, `ConnectPlatformSettings`, `CommissionLedgerEntry`, `CommissionInvoice`, `CommissionChargeAttempt`, `GatewayPriceMapping`), Onboarding & Storefront (`OnboardingQuestion`, `OnboardingAnswerOption`, `OnboardingAnswerOptionCondition`, `RecommendationRule`, `SignupSessionAnswer`, `SignupWelcomeContent`, `SignupTrustMark`, `SignupCustomerLogo`, `SignupContentSettings`), and Analytics (`AnalyticsSnapshot`, `AnalyticsReportPreference`)
- **Enums (`./Entities/`, `./Enums/`)**: `BillingCycle`, `PlanBillingCycle`, `PlanStatus`, `SubscriptionStatus`, `SubscriptionType`, `CustomerAccountSubscriptionStatus`, `InvoiceStatus`, `TransactionStatus`, `FeatureValueType`, `ExpiryBehavior`, `OverflowPolicy`, `PaymentGatewayType`, `EditionScope`, `CommissionEnums`, `RolloutEnums`, `StripeConnectEnums`
- **Events (`./Events/`)**: `BillingEvents.cs`, `CustomerAccountSubscriptionEvents.cs`
- **Specifications (`./Specifications/`)**: `EditionSpecifications`, `EntitlementsSpecifications`, `FeatureSearchSpec`, `SubscriptionSpecifications`
- **Interfaces (`./Interfaces/`)**: 42 repository contracts

## Invariants
- **Strict Tenant vs. Platform Catalog Boundary**: 22 tenant billing/entitlement aggregates carry non-nullable `Guid TenantId` (`StrictTenant`, including denormalized `InvoiceLineItem`), `QuotaReservationLease` carries `Guid? TenantId` (`HybridStrict`), 4 child entities (`OverrideCostAdjustment`, `TenantPlanFeature`, `TenantPlanPrice`, `TenantPlanVersion`) link tenant scope via parent FKs (`ChildParentScoped`), 6 sensitive platform tables (`PendingSignupSession`, `SignupSessionAnswer`, `OperationalAlert`, `AnalyticsReportPreference`, `StripeEventLog`, `PaymobEventLog`) are `PlatformOnly`, and 17 catalog/onboarding/storefront tables are `PlatformGlobalWriteFenced`.
- **Zero Peer Dependencies**: `Entitlements.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, specifications, events, and interfaces persisted by `EntitlementsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Entitlements.Application.Tests/Entitlements.Application.Tests.csproj`
