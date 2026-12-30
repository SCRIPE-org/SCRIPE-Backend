namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Declarative RLS policy classifications for the CatalogPricing, CRM, Entitlements, Finance, and Marketplace modules.
/// </summary>
internal static class RlsCommercialAndFinanceManifest
{
    public static void Register(RlsManifestBuilder builder)
    {
        // CATALOGPRICING (15 domain entities + 3 shared = 18)
        builder.Hybrid(
            "CatalogPricing",
            "CatalogItem",
            "CustomerAgreementRate",
            "DiscountRule",
            "Offering",
            "PriceBook",
            "PriceBookVersion",
            "PriceEntry",
            "PriceQuote",
            "PriceQuoteLine",
            "PriceQuoteOverride",
            "PriceSnapshot",
            "PriceSnapshotLine",
            "PricingRule",
            "ResourceRentalOffering",
            "TaxCategory"
        );

        // CRM (19 domain entities + 3 shared = 22)
        builder.Strict(
            "CRM",
            "CrmAccountContactRef",
            "CrmApprovalDecision",
            "CrmPersonContactRef",
            "CrmDealContactRole",
            "CrmIdempotencyReceipt",
            "CrmLead",
            "CrmLegacyOrigin",
            "CrmOpportunity",
            "CrmOpportunityStageHistory",
            "CrmContactOperationCorrelation",
            "CrmPipeline",
            "CrmPipelineAccess",
            "CrmPipelineRule",
            "CrmPipelineStage",
            "CrmPipelineTransition",
            "CrmRecordManagerGrant",
            "CrmSalesActivity",
            "CrmTenantSettings",
            "CrmUserPreferenceSettings"
        );

        // ENTITLEMENTS (50 domain entities + 3 shared = 53)
        builder.Strict(
            "Entitlements",
            "AnalyticsSnapshot",
            "CommissionChargeAttempt",
            "CommissionInvoice",
            "CommissionLedgerEntry",
            "DunningNotification",
            "Invoice",
            "InvoiceLineItem",
            "PaymentTransaction",
            "PlatformCommission",
            "PromotionRedemption",
            "QuotaCounter",
            "RecurringBillingAttempt",
            "TenantFeatureDefinition",
            "TenantFeatureOverride",
            "TenantPaymentGateway",
            "TenantPlan",
            "TenantPlanPromotion",
            "TenantStripeAccount",
            "TenantSubscription",
            "TrialNotification",
            "TrialSnapshot",
            "CustomerAccountSubscription"
        );
        builder.Hybrid("Entitlements", "QuotaReservationLease");
        builder.Child(
            "Entitlements",
            "OverrideCostAdjustment",
            "TenantFeatureOverride",
            "OverrideId"
        );
        builder.Child("Entitlements", "TenantPlanFeature", "TenantPlan", "TenantPlanId");
        builder.Child("Entitlements", "TenantPlanPrice", "TenantPlan", "TenantPlanId");
        builder.Child("Entitlements", "TenantPlanVersion", "TenantPlan", "TenantPlanId");
        builder.PlatformOnly(
            "Entitlements",
            "PendingSignupSession",
            "SignupSessionAnswer",
            "OperationalAlert",
            "AnalyticsReportPreference",
            "StripeEventLog",
            "PaymobEventLog"
        );
        builder.PlatformGlobalWriteFenced(
            "Entitlements",
            "ConnectPlatformSettings",
            "Edition",
            "EditionCategory",
            "EditionFeature",
            "EditionPrice",
            "EditionPromotion",
            "EditionVersion",
            "Feature",
            "GatewayPriceMapping",
            "OnboardingAnswerOption",
            "OnboardingAnswerOptionCondition",
            "OnboardingQuestion",
            "RecommendationRule",
            "SignupContentSettings",
            "SignupCustomerLogo",
            "SignupTrustMark",
            "SignupWelcomeContent"
        );

        // FINANCE (9 domain entities + 3 shared = 12)
        builder.Hybrid(
            "Finance",
            "CustomerInvoice",
            "CustomerInvoiceAdjustment",
            "CustomerInvoiceLine",
            "PaymentAllocation",
            "PaymentAllocationLine",
            "PaymentReceipt",
            "PaymentRefund",
            "PaymentRefundLine",
            "RecordedPayment"
        );

        // MARKETPLACE (14 domain entities + 3 shared = 17)
        builder.Strict("Marketplace", "AppPurchase", "AppReview", "DeveloperProfile");
        builder.Child("Marketplace", "DeveloperPayout", "DeveloperProfile", "DeveloperProfileId");
        builder.Child(
            "Marketplace",
            "AppListing",
            "DeveloperProfile",
            "DeveloperProfileId",
            allowPlatformScope: true,
            publicReadFlagClrName: "IsPublished",
            notes: "Published listings are storefront-readable; drafts and all writes are fenced to owning DeveloperProfile tenant or platform scope."
        );

        IReadOnlyList<RlsParentHopSpec> developerHop =
        [
            new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId"),
        ];
        const string listingChildNote =
            "Readable when parent AppListing is published or owned by caller developer; writes fenced to owning developer or platform.";
        builder.Child(
            "Marketplace",
            "AppPricing",
            "AppListing",
            "AppListingId",
            additionalHops: developerHop,
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: listingChildNote
        );
        builder.Child(
            "Marketplace",
            "AppScreenshot",
            "AppListing",
            "AppListingId",
            additionalHops: developerHop,
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: listingChildNote
        );
        builder.Child(
            "Marketplace",
            "AppInstallCount",
            "AppListing",
            "AppListingId",
            additionalHops: developerHop,
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: listingChildNote
        );
        builder.Child(
            "Marketplace",
            "AppCategoryMapping",
            "AppListing",
            "AppListingId",
            additionalHops: developerHop,
            allowPlatformScope: true,
            inheritParentGlobalRead: true,
            notes: listingChildNote
        );

        builder.Child(
            "Marketplace",
            "AppSubmission",
            "AppListing",
            "AppListingId",
            additionalHops: developerHop,
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Private developer submission workflow: strictly owning developer or platform scope."
        );
        builder.Child(
            "Marketplace",
            "AppReviewTask",
            "AppSubmission",
            "AppSubmissionId",
            additionalHops:
            [
                new RlsParentHopSpec("AppListing", "AppListingId"),
                new RlsParentHopSpec("DeveloperProfile", "DeveloperProfileId"),
            ],
            allowPlatformScope: true,
            inheritParentGlobalRead: false,
            notes: "Private marketplace review tasks: strictly owning developer or platform moderation scope."
        );
        builder.Child("Marketplace", "AppReviewReply", "AppReview", "AppReviewId");
        builder.PlatformGlobalWriteFenced(
            "Marketplace",
            "AppCategory",
            "MarketplaceCommissionSettings"
        );
    }
}
