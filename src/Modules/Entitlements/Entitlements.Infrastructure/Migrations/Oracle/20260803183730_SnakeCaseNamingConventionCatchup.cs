using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CommissionChargeAttempts_CommissionInvoices_COMMISSIONINVOICEID",
                table: "CommissionChargeAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionFeatures_Editions_EDITIONID",
                table: "EditionFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionFeatures_Features_FEATUREID",
                table: "EditionFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionPrices_Editions_EDITIONID",
                table: "EditionPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionPromotions_Editions_EDITIONID",
                table: "EditionPromotions");

            migrationBuilder.DropForeignKey(
                name: "FK_Editions_EditionCategories_EDITIONCATEGORYID",
                table: "Editions");

            migrationBuilder.DropForeignKey(
                name: "FK_Editions_Editions_FALLBACKEDITIONID",
                table: "Editions");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionVersions_Editions_EDITIONID",
                table: "EditionVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_GatewayPriceMappings_EditionPrices_EDITIONPRICEID",
                table: "GatewayPriceMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLineItems_Invoices_INVOICEID",
                table: "InvoiceLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_TenantSubscriptions_SUBSCRIPTIONID",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_LeadActivities_PlatformLeads_LEADID",
                table: "LeadActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_LEADID",
                table: "LeadCommunicationLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_ANSWEROPTIONID",
                table: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingAnswerOptions_OnboardingQuestions_ONBOARDINGQUESTIONID",
                table: "OnboardingAnswerOptions");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingQuestions_EditionCategories_EDITIONCATEGORYID",
                table: "OnboardingQuestions");

            migrationBuilder.DropForeignKey(
                name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_OVERRIDEID",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformCommissions_TenantStripeAccounts_TENANTSTRIPEACCOUNTID",
                table: "PlatformCommissions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformCommissions_UserSubscriptions_USERSUBSCRIPTIONID",
                table: "PlatformCommissions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads");

            migrationBuilder.DropForeignKey(
                name: "FK_PromotionRedemptions_EditionPromotions_PROMOTIONID",
                table: "PromotionRedemptions");

            migrationBuilder.DropForeignKey(
                name: "FK_RecommendationRules_EditionCategories_EDITIONCATEGORYID",
                table: "RecommendationRules");

            migrationBuilder.DropForeignKey(
                name: "FK_RecommendationRules_Editions_RECOMMENDEDEDITIONID",
                table: "RecommendationRules");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureOverrides_Features_FEATUREID",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantPlans_TENANTPLANID",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanPrices_TenantPlans_TENANTPLANID",
                table: "TenantPlanPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanPromotions_TenantPlans_TENANTPLANID",
                table: "TenantPlanPromotions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlans_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanVersions_TenantPlans_TENANTPLANID",
                table: "TenantPlanVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_EDITIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_TRIALSNAPSHOTS_TenantSubscriptions_SUBSCRIPTIONID",
                table: "TRIALSNAPSHOTS");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PROMOTIONID",
                table: "UserSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlans_TENANTPLANID",
                table: "UserSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Invoices",
                table: "Invoices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Features",
                table: "Features");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Editions",
                table: "Editions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_UserSubscriptions",
                table: "UserSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TRIALSNAPSHOTS",
                table: "TRIALSNAPSHOTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TrialNotifications",
                table: "TrialNotifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantSubscriptions",
                table: "TenantSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantStripeAccounts",
                table: "TenantStripeAccounts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPlanVersions",
                table: "TenantPlanVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPlans",
                table: "TenantPlans");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPlanPromotions",
                table: "TenantPlanPromotions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPlanPrices",
                table: "TenantPlanPrices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPlanFeatures",
                table: "TenantPlanFeatures");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantPaymentGateways",
                table: "TenantPaymentGateways");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantFeatureOverrides",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TenantFeatureDefinitions",
                table: "TenantFeatureDefinitions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_StripeEventLogs",
                table: "StripeEventLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SignupWelcomeContents",
                table: "SignupWelcomeContents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SignupTrustMarks",
                table: "SignupTrustMarks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SignupSessionAnswers",
                table: "SignupSessionAnswers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SignupCustomerLogos",
                table: "SignupCustomerLogos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SignupContentSettings",
                table: "SignupContentSettings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RecurringBillingAttempts",
                table: "RecurringBillingAttempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RecommendationRules",
                table: "RecommendationRules");

            migrationBuilder.DropPrimaryKey(
                name: "PK_QuotaCounters",
                table: "QuotaCounters");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PromotionRedemptions",
                table: "PromotionRedemptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformLeads",
                table: "PlatformLeads");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatformCommissions",
                table: "PlatformCommissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PendingSignupSessions",
                table: "PendingSignupSessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PaymobEventLogs",
                table: "PaymobEventLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PaymentTransactions",
                table: "PaymentTransactions");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OverrideCostAdjustments",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OperationalAlerts",
                table: "OperationalAlerts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OnboardingQuestions",
                table: "OnboardingQuestions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OnboardingAnswerOptions",
                table: "OnboardingAnswerOptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OnboardingAnswerOptionConditions",
                table: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LeadCommunicationLogs",
                table: "LeadCommunicationLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LeadActivities",
                table: "LeadActivities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_InvoiceLineItems",
                table: "InvoiceLineItems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GatewayPriceMappings",
                table: "GatewayPriceMappings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EditionVersions",
                table: "EditionVersions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EditionPromotions",
                table: "EditionPromotions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EditionPrices",
                table: "EditionPrices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EditionFeatures",
                table: "EditionFeatures");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EditionCategories",
                table: "EditionCategories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DUNNINGNOTIFICATIONS",
                table: "DUNNINGNOTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConnectPlatformSettings",
                table: "ConnectPlatformSettings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CommissionLedgerEntries",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CommissionInvoices",
                table: "CommissionInvoices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CommissionChargeAttempts",
                table: "CommissionChargeAttempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsSnapshots",
                table: "AnalyticsSnapshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsReportPreferences",
                table: "AnalyticsReportPreferences");

            migrationBuilder.RenameTable(
                name: "Invoices",
                newName: "INVOICES");

            migrationBuilder.RenameTable(
                name: "Features",
                newName: "FEATURES");

            migrationBuilder.RenameTable(
                name: "Editions",
                newName: "EDITIONS");

            migrationBuilder.RenameTable(
                name: "UserSubscriptions",
                newName: "USER_SUBSCRIPTIONS");

            migrationBuilder.RenameTable(
                name: "TRIALSNAPSHOTS",
                newName: "TRIAL_SNAPSHOTS");

            migrationBuilder.RenameTable(
                name: "TrialNotifications",
                newName: "TRIAL_NOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "TenantSubscriptions",
                newName: "TENANT_SUBSCRIPTIONS");

            migrationBuilder.RenameTable(
                name: "TenantStripeAccounts",
                newName: "TENANT_STRIPE_ACCOUNTS");

            migrationBuilder.RenameTable(
                name: "TenantPlanVersions",
                newName: "TENANT_PLAN_VERSIONS");

            migrationBuilder.RenameTable(
                name: "TenantPlans",
                newName: "TENANT_PLANS");

            migrationBuilder.RenameTable(
                name: "TenantPlanPromotions",
                newName: "TENANT_PLAN_PROMOTIONS");

            migrationBuilder.RenameTable(
                name: "TenantPlanPrices",
                newName: "TENANT_PLAN_PRICES");

            migrationBuilder.RenameTable(
                name: "TenantPlanFeatures",
                newName: "TENANT_PLAN_FEATURES");

            migrationBuilder.RenameTable(
                name: "TenantPaymentGateways",
                newName: "TENANT_PAYMENT_GATEWAYS");

            migrationBuilder.RenameTable(
                name: "TenantFeatureOverrides",
                newName: "TENANT_FEATURE_OVERRIDES");

            migrationBuilder.RenameTable(
                name: "TenantFeatureDefinitions",
                newName: "TENANT_FEATURE_DEFINITIONS");

            migrationBuilder.RenameTable(
                name: "StripeEventLogs",
                newName: "STRIPE_EVENT_LOGS");

            migrationBuilder.RenameTable(
                name: "SignupWelcomeContents",
                newName: "SIGNUP_WELCOME_CONTENTS");

            migrationBuilder.RenameTable(
                name: "SignupTrustMarks",
                newName: "SIGNUP_TRUST_MARKS");

            migrationBuilder.RenameTable(
                name: "SignupSessionAnswers",
                newName: "SIGNUP_SESSION_ANSWERS");

            migrationBuilder.RenameTable(
                name: "SignupCustomerLogos",
                newName: "SIGNUP_CUSTOMER_LOGOS");

            migrationBuilder.RenameTable(
                name: "SignupContentSettings",
                newName: "SIGNUP_CONTENT_SETTINGS");

            migrationBuilder.RenameTable(
                name: "RecurringBillingAttempts",
                newName: "RECURRING_BILLING_ATTEMPTS");

            migrationBuilder.RenameTable(
                name: "RecommendationRules",
                newName: "RECOMMENDATION_RULES");

            migrationBuilder.RenameTable(
                name: "QuotaCounters",
                newName: "QUOTA_COUNTERS");

            migrationBuilder.RenameTable(
                name: "PromotionRedemptions",
                newName: "PROMOTION_REDEMPTIONS");

            migrationBuilder.RenameTable(
                name: "PlatformLeads",
                newName: "PLATFORM_LEADS");

            migrationBuilder.RenameTable(
                name: "PlatformCommissions",
                newName: "PLATFORM_COMMISSIONS");

            migrationBuilder.RenameTable(
                name: "PendingSignupSessions",
                newName: "PENDING_SIGNUP_SESSIONS");

            migrationBuilder.RenameTable(
                name: "PaymobEventLogs",
                newName: "PAYMOB_EVENT_LOGS");

            migrationBuilder.RenameTable(
                name: "PaymentTransactions",
                newName: "PAYMENT_TRANSACTIONS");

            migrationBuilder.RenameTable(
                name: "OverrideCostAdjustments",
                newName: "OVERRIDE_COST_ADJUSTMENTS");

            migrationBuilder.RenameTable(
                name: "OperationalAlerts",
                newName: "OPERATIONAL_ALERTS");

            migrationBuilder.RenameTable(
                name: "OnboardingQuestions",
                newName: "ONBOARDING_QUESTIONS");

            migrationBuilder.RenameTable(
                name: "OnboardingAnswerOptions",
                newName: "ONBOARDING_ANSWER_OPTIONS");

            migrationBuilder.RenameTable(
                name: "OnboardingAnswerOptionConditions",
                newName: "ONBOARDING_ANSWER_OPTION_CONDITIONS");

            migrationBuilder.RenameTable(
                name: "LeadCommunicationLogs",
                newName: "LEAD_COMMUNICATION_LOGS");

            migrationBuilder.RenameTable(
                name: "LeadActivities",
                newName: "LEAD_ACTIVITIES");

            migrationBuilder.RenameTable(
                name: "InvoiceLineItems",
                newName: "INVOICE_LINE_ITEMS");

            migrationBuilder.RenameTable(
                name: "GatewayPriceMappings",
                newName: "GATEWAY_PRICE_MAPPINGS");

            migrationBuilder.RenameTable(
                name: "EditionVersions",
                newName: "EDITION_VERSIONS");

            migrationBuilder.RenameTable(
                name: "EditionPromotions",
                newName: "EDITION_PROMOTIONS");

            migrationBuilder.RenameTable(
                name: "EditionPrices",
                newName: "EDITION_PRICES");

            migrationBuilder.RenameTable(
                name: "EditionFeatures",
                newName: "EDITION_FEATURES");

            migrationBuilder.RenameTable(
                name: "EditionCategories",
                newName: "EDITION_CATEGORIES");

            migrationBuilder.RenameTable(
                name: "DUNNINGNOTIFICATIONS",
                newName: "DUNNING_NOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "ConnectPlatformSettings",
                newName: "CONNECT_PLATFORM_SETTINGS");

            migrationBuilder.RenameTable(
                name: "CommissionLedgerEntries",
                newName: "COMMISSION_LEDGER_ENTRIES");

            migrationBuilder.RenameTable(
                name: "CommissionInvoices",
                newName: "COMMISSION_INVOICES");

            migrationBuilder.RenameTable(
                name: "CommissionChargeAttempts",
                newName: "COMMISSION_CHARGE_ATTEMPTS");

            migrationBuilder.RenameTable(
                name: "AnalyticsSnapshots",
                newName: "ANALYTICS_SNAPSHOTS");

            migrationBuilder.RenameTable(
                name: "AnalyticsReportPreferences",
                newName: "ANALYTICS_REPORT_PREFERENCES");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "INVOICES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TAXAMOUNT",
                table: "INVOICES",
                newName: "TAX_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "SUBTOTAL",
                table: "INVOICES",
                newName: "SUB_TOTAL");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "INVOICES",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEPAYMENTINTENTID",
                table: "INVOICES",
                newName: "STRIPE_PAYMENT_INTENT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEINVOICEID",
                table: "INVOICES",
                newName: "STRIPE_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "SEQUENCENUMBER",
                table: "INVOICES",
                newName: "SEQUENCE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "PDFURL",
                table: "INVOICES",
                newName: "PDF_URL");

            migrationBuilder.RenameColumn(
                name: "PAIDAT",
                table: "INVOICES",
                newName: "PAID_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "INVOICES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "INVOICES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "INVOICES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "INVOICES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICENUMBER",
                table: "INVOICES",
                newName: "INVOICE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "DUEDATE",
                table: "INVOICES",
                newName: "DUE_DATE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTAMOUNT",
                table: "INVOICES",
                newName: "DISCOUNT_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "INVOICES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "INVOICES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "INVOICES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "INVOICES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "INVOICES",
                newName: "BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_STATUS",
                table: "INVOICES",
                newName: "IX_INVOICES_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_TENANTID",
                table: "INVOICES",
                newName: "IX_INVOICES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_SUBSCRIPTIONID",
                table: "INVOICES",
                newName: "IX_INVOICES_SUBSCRIPTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_STRIPEINVOICEID",
                table: "INVOICES",
                newName: "IX_INVOICES_STRIPE_INVOICE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_ISDELETED",
                table: "INVOICES",
                newName: "IX_INVOICES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_INVOICENUMBER",
                table: "INVOICES",
                newName: "IX_INVOICES_INVOICE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "VALUETYPE",
                table: "FEATURES",
                newName: "VALUE_TYPE");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "FEATURES",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "FEATURES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "FEATURES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISVISIBLEINUI",
                table: "FEATURES",
                newName: "IS_VISIBLE_IN_U_I");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "FEATURES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISMARKETINGONLY",
                table: "FEATURES",
                newName: "IS_MARKETING_ONLY");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "FEATURES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "FEATURES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEEN",
                table: "FEATURES",
                newName: "DISPLAY_NAME_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEAR",
                table: "FEATURES",
                newName: "DISPLAY_NAME_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "FEATURES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "FEATURES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTVALUE",
                table: "FEATURES",
                newName: "DEFAULT_VALUE");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "FEATURES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "FEATURES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_Features_NAME",
                table: "FEATURES",
                newName: "IX_FEATURES_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_Features_MODULE",
                table: "FEATURES",
                newName: "IX_FEATURES_MODULE");

            migrationBuilder.RenameIndex(
                name: "IX_Features_CATEGORY",
                table: "FEATURES",
                newName: "IX_FEATURES_CATEGORY");

            migrationBuilder.RenameIndex(
                name: "IX_Features_ISDELETED",
                table: "FEATURES",
                newName: "IX_FEATURES_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TRIALISFREE",
                table: "EDITIONS",
                newName: "TRIAL_IS_FREE");

            migrationBuilder.RenameColumn(
                name: "TRIALDURATIONDAYS",
                table: "EDITIONS",
                newName: "TRIAL_DURATION_DAYS");

            migrationBuilder.RenameColumn(
                name: "TRIALDISCOUNTPERCENT",
                table: "EDITIONS",
                newName: "TRIAL_DISCOUNT_PERCENT");

            migrationBuilder.RenameColumn(
                name: "TIERLEVEL",
                table: "EDITIONS",
                newName: "TIER_LEVEL");

            migrationBuilder.RenameColumn(
                name: "STRIPEPRODUCTID",
                table: "EDITIONS",
                newName: "STRIPE_PRODUCT_ID");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDATIONLABELS",
                table: "EDITIONS",
                newName: "RECOMMENDATION_LABELS");

            migrationBuilder.RenameColumn(
                name: "OVERFLOWPOLICY",
                table: "EDITIONS",
                newName: "OVERFLOW_POLICY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXACTIVESUBSCRIPTIONS",
                table: "EDITIONS",
                newName: "MAX_ACTIVE_SUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "EDITIONS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISSELFSERVICEENABLED",
                table: "EDITIONS",
                newName: "IS_SELF_SERVICE_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISRETIRED",
                table: "EDITIONS",
                newName: "IS_RETIRED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISCONTACTSALESONLY",
                table: "EDITIONS",
                newName: "IS_CONTACT_SALES_ONLY");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRACEPERIODDAYS",
                table: "EDITIONS",
                newName: "GRACE_PERIOD_DAYS");

            migrationBuilder.RenameColumn(
                name: "FALLBACKEDITIONID",
                table: "EDITIONS",
                newName: "FALLBACK_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "EDITIONCATEGORYID",
                table: "EDITIONS",
                newName: "EDITION_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEEN",
                table: "EDITIONS",
                newName: "DISPLAY_NAME_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEAR",
                table: "EDITIONS",
                newName: "DISPLAY_NAME_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CURRENTVERSION",
                table: "EDITIONS",
                newName: "CURRENT_VERSION");

            migrationBuilder.RenameColumn(
                name: "CREATEDBYTENANTID",
                table: "EDITIONS",
                newName: "CREATED_BY_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONNECTCOMMISSIONRATE",
                table: "EDITIONS",
                newName: "CONNECT_COMMISSION_RATE");

            migrationBuilder.RenameColumn(
                name: "ALLOWYEARLY",
                table: "EDITIONS",
                newName: "ALLOW_YEARLY");

            migrationBuilder.RenameColumn(
                name: "ALLOWTRIAL",
                table: "EDITIONS",
                newName: "ALLOW_TRIAL");

            migrationBuilder.RenameColumn(
                name: "ALLOWMONTHLY",
                table: "EDITIONS",
                newName: "ALLOW_MONTHLY");

            migrationBuilder.RenameColumn(
                name: "ALLOWLIFETIME",
                table: "EDITIONS",
                newName: "ALLOW_LIFETIME");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_NAME",
                table: "EDITIONS",
                newName: "IX_EDITIONS_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_ISRETIRED",
                table: "EDITIONS",
                newName: "IX_EDITIONS_IS_RETIRED");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_ISDELETED",
                table: "EDITIONS",
                newName: "IX_EDITIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_FALLBACKEDITIONID",
                table: "EDITIONS",
                newName: "IX_EDITIONS_FALLBACK_EDITION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_EDITIONCATEGORYID",
                table: "EDITIONS",
                newName: "IX_EDITIONS_EDITION_CATEGORY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_CREATEDBYTENANTID",
                table: "EDITIONS",
                newName: "IX_EDITIONS_CREATED_BY_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "USERID",
                table: "USER_SUBSCRIPTIONS",
                newName: "USER_ID");

            migrationBuilder.RenameColumn(
                name: "TRIALENDSAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "TRIAL_ENDS_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANVERSIONNUMBER",
                table: "USER_SUBSCRIPTIONS",
                newName: "TENANT_PLAN_VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANID",
                table: "USER_SUBSCRIPTIONS",
                newName: "TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "USER_SUBSCRIPTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUSPENDEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "SUSPENDED_AT");

            migrationBuilder.RenameColumn(
                name: "STARTEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "STARTED_AT");

            migrationBuilder.RenameColumn(
                name: "PROMOTIONID",
                table: "USER_SUBSCRIPTIONS",
                newName: "PROMOTION_ID");

            migrationBuilder.RenameColumn(
                name: "PROMOTIONCODE",
                table: "USER_SUBSCRIPTIONS",
                newName: "PROMOTION_CODE");

            migrationBuilder.RenameColumn(
                name: "PAYMENTMETHOD",
                table: "USER_SUBSCRIPTIONS",
                newName: "PAYMENT_METHOD");

            migrationBuilder.RenameColumn(
                name: "ORIGINALPRICE",
                table: "USER_SUBSCRIPTIONS",
                newName: "ORIGINAL_PRICE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "USER_SUBSCRIPTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSELFSERVICE",
                table: "USER_SUBSCRIPTIONS",
                newName: "IS_SELF_SERVICE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "USER_SUBSCRIPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISAUTORENEW",
                table: "USER_SUBSCRIPTIONS",
                newName: "IS_AUTO_RENEW");

            migrationBuilder.RenameColumn(
                name: "GRACEPERIODENDSAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "GRACE_PERIOD_ENDS_AT");

            migrationBuilder.RenameColumn(
                name: "EXTERNALREF",
                table: "USER_SUBSCRIPTIONS",
                newName: "EXTERNAL_REF");

            migrationBuilder.RenameColumn(
                name: "EXTERNALPAYMENTID",
                table: "USER_SUBSCRIPTIONS",
                newName: "EXTERNAL_PAYMENT_ID");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTAMOUNT",
                table: "USER_SUBSCRIPTIONS",
                newName: "DISCOUNT_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "USER_SUBSCRIPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "USER_SUBSCRIPTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CANCELLEDAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "CANCELLED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_USERID_TENANTID_STATUS",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_USER_ID_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_USERID",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_USER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_TRIALENDSAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_TRIAL_ENDS_AT");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_TENANTPLANID",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_TENANT_PLAN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_TENANTID",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_STATUS",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_PROMOTIONID",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_PROMOTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_ISDELETED",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_EXPIRESAT",
                table: "USER_SUBSCRIPTIONS",
                newName: "IX_USER_SUBSCRIPTIONS_EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "USERGROUPCOUNT",
                table: "TRIAL_SNAPSHOTS",
                newName: "USER_GROUP_COUNT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TRIAL_SNAPSHOTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBTENANTCOUNT",
                table: "TRIAL_SNAPSHOTS",
                newName: "SUB_TENANT_COUNT");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "TRIAL_SNAPSHOTS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "ROLECOUNT",
                table: "TRIAL_SNAPSHOTS",
                newName: "ROLE_COUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TRIAL_SNAPSHOTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TRIAL_SNAPSHOTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TRIAL_SNAPSHOTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TRIAL_SNAPSHOTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TRIAL_SNAPSHOTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TRIAL_SNAPSHOTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TRIAL_SNAPSHOTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TRIAL_SNAPSHOTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CAPTUREDAT",
                table: "TRIAL_SNAPSHOTS",
                newName: "CAPTURED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINCOUNT",
                table: "TRIAL_SNAPSHOTS",
                newName: "ADMIN_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_TRIALSNAPSHOTS_SUBSCRIPTIONID",
                table: "TRIAL_SNAPSHOTS",
                newName: "IX_TRIAL_SNAPSHOTS_SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TRIAL_NOTIFICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "TRIAL_NOTIFICATIONS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "SENTTOEMAIL",
                table: "TRIAL_NOTIFICATIONS",
                newName: "SENT_TO_EMAIL");

            migrationBuilder.RenameColumn(
                name: "SENTAT",
                table: "TRIAL_NOTIFICATIONS",
                newName: "SENT_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TRIAL_NOTIFICATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TRIAL_NOTIFICATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TRIAL_NOTIFICATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TRIAL_NOTIFICATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TRIAL_NOTIFICATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TRIAL_NOTIFICATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TRIAL_NOTIFICATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TRIAL_NOTIFICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_TENANTID",
                table: "TRIAL_NOTIFICATIONS",
                newName: "IX_TRIAL_NOTIFICATIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_SUBSCRIPTIONID_STAGE",
                table: "TRIAL_NOTIFICATIONS",
                newName: "IX_TRIAL_NOTIFICATIONS_SUBSCRIPTION_ID_STAGE");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_ISDELETED",
                table: "TRIAL_NOTIFICATIONS",
                newName: "IX_TRIAL_NOTIFICATIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TRIALENDSAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "TRIAL_ENDS_AT");

            migrationBuilder.RenameColumn(
                name: "TOTALAMOUNTUSD",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "TOTAL_AMOUNT_USD");

            migrationBuilder.RenameColumn(
                name: "TOTALAMOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "TOTAL_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUSPENSIONREASON",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "SUSPENSION_REASON");

            migrationBuilder.RenameColumn(
                name: "STARTDATE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "START_DATE");

            migrationBuilder.RenameColumn(
                name: "REFUNDTYPE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "REFUND_TYPE");

            migrationBuilder.RenameColumn(
                name: "REFUNDREASON",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "REFUND_REASON");

            migrationBuilder.RenameColumn(
                name: "REFUNDEDAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "REFUNDED_AT");

            migrationBuilder.RenameColumn(
                name: "REFUNDAMOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "REFUND_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "PROMOTIONEXPIRESAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "PROMOTION_EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "PROMOTIONDISCOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "PROMOTION_DISCOUNT");

            migrationBuilder.RenameColumn(
                name: "PAYMENTGATEWAY",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "PAYMENT_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "NEGOTIATEDAMOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "NEGOTIATED_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISCUSTOMPRICE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IS_CUSTOM_PRICE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRACEPERIODENDSAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "GRACE_PERIOD_ENDS_AT");

            migrationBuilder.RenameColumn(
                name: "GATEWAYSUBSCRIPTIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "GATEWAY_SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYCUSTOMERID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "GATEWAY_CUSTOMER_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYCHECKOUTSESSIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "GATEWAY_CHECKOUT_SESSION_ID");

            migrationBuilder.RenameColumn(
                name: "EXPIRYBEHAVIOR",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "EXPIRY_BEHAVIOR");

            migrationBuilder.RenameColumn(
                name: "EXCHANGERATETOUSD",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "EXCHANGE_RATE_TO_USD");

            migrationBuilder.RenameColumn(
                name: "ENDDATE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "END_DATE");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADEDFROMTYPE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DOWNGRADED_FROM_TYPE");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADEDFROMENDDATE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DOWNGRADED_FROM_END_DATE");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADEDFROMEDITIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DOWNGRADED_FROM_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADEDAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DOWNGRADED_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCYSTAMP",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "CONCURRENCY_STAMP");

            migrationBuilder.RenameColumn(
                name: "BASEAMOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "BASE_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "APPLIEDPROMOTIONNAME",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "APPLIED_PROMOTION_NAME");

            migrationBuilder.RenameColumn(
                name: "APPLIEDPROMOTIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "APPLIED_PROMOTION_ID");

            migrationBuilder.RenameColumn(
                name: "APPLIEDPROMOCODE",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "APPLIED_PROMO_CODE");

            migrationBuilder.RenameColumn(
                name: "ADJUSTMENTAMOUNT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "ADJUSTMENT_AMOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_TRIALENDSAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_TRIAL_ENDS_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_TENANTID_TYPE_STATUS",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID_TYPE_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_TENANTID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_ISDELETED",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_GRACEPERIODENDSAT",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_GRACE_PERIOD_ENDS_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_GATEWAYSUBSCRIPTIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_GATEWAY_SUBSCRIPTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_EDITIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_EDITION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID",
                table: "TENANT_SUBSCRIPTIONS",
                newName: "IX_TENANT_SUBSCRIPTIONS_DOWNGRADED_FROM_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "TOTALPAYOUTSCOUNT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "TOTAL_PAYOUTS_COUNT");

            migrationBuilder.RenameColumn(
                name: "TOTALPAYOUTSAMOUNT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "TOTAL_PAYOUTS_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEACCOUNTID",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "STRIPE_ACCOUNT_ID");

            migrationBuilder.RenameColumn(
                name: "PAYOUTSENABLED",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "PAYOUTS_ENABLED");

            migrationBuilder.RenameColumn(
                name: "PAYOUTDELAYDAYS",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "PAYOUT_DELAY_DAYS");

            migrationBuilder.RenameColumn(
                name: "ONBOARDINGSTATUS",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "ONBOARDING_STATUS");

            migrationBuilder.RenameColumn(
                name: "ONBOARDINGCOMPLETEDAT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "ONBOARDING_COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTPAYOUTAT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "LAST_PAYOUT_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISABLEDREASON",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "DISABLED_REASON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTCURRENCY",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "DEFAULT_CURRENCY");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONRATE",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "COMMISSION_RATE");

            migrationBuilder.RenameColumn(
                name: "CHARGESENABLED",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "CHARGES_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ACCOUNTTYPE",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "ACCOUNT_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_TENANTID",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IX_TENANT_STRIPE_ACCOUNTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_STRIPEACCOUNTID",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IX_TENANT_STRIPE_ACCOUNTS_STRIPE_ACCOUNT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_ONBOARDINGSTATUS",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IX_TENANT_STRIPE_ACCOUNTS_ONBOARDING_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_ISDELETED",
                table: "TENANT_STRIPE_ACCOUNTS",
                newName: "IX_TENANT_STRIPE_ACCOUNTS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "VERSIONNUMBER",
                table: "TENANT_PLAN_VERSIONS",
                newName: "VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANID",
                table: "TENANT_PLAN_VERSIONS",
                newName: "TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDBY",
                table: "TENANT_PLAN_VERSIONS",
                newName: "PUBLISHED_BY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDAT",
                table: "TENANT_PLAN_VERSIONS",
                newName: "PUBLISHED_AT");

            migrationBuilder.RenameColumn(
                name: "PRICINGSNAPSHOTJSON",
                table: "TENANT_PLAN_VERSIONS",
                newName: "PRICING_SNAPSHOT_JSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PLAN_VERSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PLAN_VERSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATUREVALUESJSON",
                table: "TENANT_PLAN_VERSIONS",
                newName: "FEATURE_VALUES_JSON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PLAN_VERSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PLAN_VERSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PLAN_VERSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PLAN_VERSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CHANGENOTES",
                table: "TENANT_PLAN_VERSIONS",
                newName: "CHANGE_NOTES");

            migrationBuilder.RenameColumn(
                name: "ARCHIVEDAT",
                table: "TENANT_PLAN_VERSIONS",
                newName: "ARCHIVED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID_VERSIONNUMBER",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID_VERSION_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_STATUS",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IX_TENANT_PLAN_VERSIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_ISDELETED",
                table: "TENANT_PLAN_VERSIONS",
                newName: "IX_TENANT_PLAN_VERSIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TRIALISFREE",
                table: "TENANT_PLANS",
                newName: "TRIAL_IS_FREE");

            migrationBuilder.RenameColumn(
                name: "TRIALDISCOUNTPERCENT",
                table: "TENANT_PLANS",
                newName: "TRIAL_DISCOUNT_PERCENT");

            migrationBuilder.RenameColumn(
                name: "TRIALDAYS",
                table: "TENANT_PLANS",
                newName: "TRIAL_DAYS");

            migrationBuilder.RenameColumn(
                name: "TIERLEVEL",
                table: "TENANT_PLANS",
                newName: "TIER_LEVEL");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_PLANS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "TENANT_PLANS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PLANS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PLANS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXUSERS",
                table: "TENANT_PLANS",
                newName: "MAX_USERS");

            migrationBuilder.RenameColumn(
                name: "MAXSUBSCRIBERS",
                table: "TENANT_PLANS",
                newName: "MAX_SUBSCRIBERS");

            migrationBuilder.RenameColumn(
                name: "ISSELFSERVICEENABLED",
                table: "TENANT_PLANS",
                newName: "IS_SELF_SERVICE_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISRETIRED",
                table: "TENANT_PLANS",
                newName: "IS_RETIRED");

            migrationBuilder.RenameColumn(
                name: "ISPUBLIC",
                table: "TENANT_PLANS",
                newName: "IS_PUBLIC");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PLANS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISCONTACTSALESONLY",
                table: "TENANT_PLANS",
                newName: "IS_CONTACT_SALES_ONLY");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PLANS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONNAME",
                table: "TENANT_PLANS",
                newName: "ICON_NAME");

            migrationBuilder.RenameColumn(
                name: "GRACEPERIODDAYS",
                table: "TENANT_PLANS",
                newName: "GRACE_PERIOD_DAYS");

            migrationBuilder.RenameColumn(
                name: "FALLBACKPLANID",
                table: "TENANT_PLANS",
                newName: "FALLBACK_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEEN",
                table: "TENANT_PLANS",
                newName: "DISPLAY_NAME_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEAR",
                table: "TENANT_PLANS",
                newName: "DISPLAY_NAME_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PLANS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PLANS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CURRENTVERSION",
                table: "TENANT_PLANS",
                newName: "CURRENT_VERSION");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PLANS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PLANS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BADGETEXT",
                table: "TENANT_PLANS",
                newName: "BADGE_TEXT");

            migrationBuilder.RenameColumn(
                name: "ALLOWYEARLY",
                table: "TENANT_PLANS",
                newName: "ALLOW_YEARLY");

            migrationBuilder.RenameColumn(
                name: "ALLOWTRIAL",
                table: "TENANT_PLANS",
                newName: "ALLOW_TRIAL");

            migrationBuilder.RenameColumn(
                name: "ALLOWMONTHLY",
                table: "TENANT_PLANS",
                newName: "ALLOW_MONTHLY");

            migrationBuilder.RenameColumn(
                name: "ALLOWLIFETIME",
                table: "TENANT_PLANS",
                newName: "ALLOW_LIFETIME");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_TENANTID_SORTORDER",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_TENANT_ID_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_TENANTID_NAME",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_TENANT_ID_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_TENANTID",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_STATUS",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_ISPUBLIC",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_IS_PUBLIC");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_ISDELETED",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_ISACTIVE",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_IS_ACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_FALLBACKPLANID",
                table: "TENANT_PLANS",
                newName: "IX_TENANT_PLANS_FALLBACK_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANID",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STARTSAT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "STARTS_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MINIMUMAMOUNT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "MINIMUM_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "MAXREDEMPTIONS",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "MAX_REDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "ISSTACKABLE",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IS_STACKABLE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISAUTOAPPLIED",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IS_AUTO_APPLIED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTVALUE",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "DISCOUNT_VALUE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTTYPE",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "DISCOUNT_TYPE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CURRENTREDEMPTIONS",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "CURRENT_REDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLICABLECYCLES",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "APPLICABLE_CYCLES");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_TENANTPLANID",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IX_TENANT_PLAN_PROMOTIONS_TENANT_PLAN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_TENANTID_CODE",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_TENANTID",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_ISDELETED",
                table: "TENANT_PLAN_PROMOTIONS",
                newName: "IX_TENANT_PLAN_PROMOTIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANID",
                table: "TENANT_PLAN_PRICES",
                newName: "TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PLAN_PRICES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PLAN_PRICES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PLAN_PRICES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PLAN_PRICES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PLAN_PRICES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PLAN_PRICES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PLAN_PRICES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PLAN_PRICES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "TENANT_PLAN_PRICES",
                newName: "BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID_CURRENCY_BILLINGCYCLE",
                table: "TENANT_PLAN_PRICES",
                newName: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID_CURRENCY_BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID",
                table: "TENANT_PLAN_PRICES",
                newName: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTPLANID",
                table: "TENANT_PLAN_FEATURES",
                newName: "TENANT_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTFEATUREDEFINITIONID",
                table: "TENANT_PLAN_FEATURES",
                newName: "TENANT_FEATURE_DEFINITION_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PLAN_FEATURES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PLAN_FEATURES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PLAN_FEATURES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PLAN_FEATURES",
                newName: "DELETED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_TENANTFEATUREDEFINITIONID",
                table: "TENANT_PLAN_FEATURES",
                newName: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID_TENANT_FEATURE_DEFINITION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID",
                table: "TENANT_PLAN_FEATURES",
                newName: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_TENANTFEATUREDEFINITIONID",
                table: "TENANT_PLAN_FEATURES",
                newName: "IX_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MERCHANTID",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "MERCHANT_ID");

            migrationBuilder.RenameColumn(
                name: "LASTVERIFIEDAT",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "LAST_VERIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISVERIFIED",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_VERIFIED");

            migrationBuilder.RenameColumn(
                name: "ISTESTMODE",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_TEST_MODE");

            migrationBuilder.RenameColumn(
                name: "ISENABLED",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_ENABLED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISDEFAULT",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_DEFAULT");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTEDWEBHOOKSECRET",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "ENCRYPTED_WEBHOOK_SECRET");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTEDSECRETKEY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "ENCRYPTED_SECRET_KEY");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTEDAPIKEY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "ENCRYPTED_API_KEY");

            migrationBuilder.RenameColumn(
                name: "DISPLAYLABEL",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "DISPLAY_LABEL");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPaymentGateways_TENANTID_GATEWAY",
                table: "TENANT_PAYMENT_GATEWAYS",
                newName: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATUREID",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "FEATURE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID_FEATURE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_TENANTID",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_ISDELETED",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IX_TENANT_FEATURE_OVERRIDES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_FEATUREID",
                table: "TENANT_FEATURE_OVERRIDES",
                newName: "IX_TENANT_FEATURE_OVERRIDES_FEATURE_ID");

            migrationBuilder.RenameColumn(
                name: "VALUETYPE",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "VALUE_TYPE");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEEN",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "DISPLAY_NAME_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEAR",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "DISPLAY_NAME_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTVALUE",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "DEFAULT_VALUE");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID_KEY",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_ISDELETED",
                table: "TENANT_FEATURE_DEFINITIONS",
                newName: "IX_TENANT_FEATURE_DEFINITIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "STRIPEEVENTID",
                table: "STRIPE_EVENT_LOGS",
                newName: "STRIPE_EVENT_ID");

            migrationBuilder.RenameColumn(
                name: "SAFEMETADATAJSON",
                table: "STRIPE_EVENT_LOGS",
                newName: "SAFE_METADATA_JSON");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDAT",
                table: "STRIPE_EVENT_LOGS",
                newName: "PROCESSED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "STRIPE_EVENT_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "STRIPE_EVENT_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "STRIPE_EVENT_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "STRIPE_EVENT_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENTTYPE",
                table: "STRIPE_EVENT_LOGS",
                newName: "EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "STRIPE_EVENT_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "STRIPE_EVENT_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "STRIPE_EVENT_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "STRIPE_EVENT_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "STRIPE_EVENT_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTCOUNT",
                table: "STRIPE_EVENT_LOGS",
                newName: "ATTEMPT_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_STRIPEEVENTID",
                table: "STRIPE_EVENT_LOGS",
                newName: "IX_STRIPE_EVENT_LOGS_STRIPE_EVENT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_STATUS_PROCESSEDAT",
                table: "STRIPE_EVENT_LOGS",
                newName: "IX_STRIPE_EVENT_LOGS_STATUS_PROCESSED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_ISDELETED",
                table: "STRIPE_EVENT_LOGS",
                newName: "IX_STRIPE_EVENT_LOGS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TRUSTEDBYLABELEN",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "TRUSTED_BY_LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "TRUSTEDBYLABELAR",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "TRUSTED_BY_LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "TRUSTEDBYCOUNT",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "TRUSTED_BY_COUNT");

            migrationBuilder.RenameColumn(
                name: "SUBCOPYEN",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "SUBCOPY_EN");

            migrationBuilder.RenameColumn(
                name: "SUBCOPYAR",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "SUBCOPY_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HEADLINEEN",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "HEADLINE_EN");

            migrationBuilder.RenameColumn(
                name: "HEADLINEAR",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "HEADLINE_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CTALABELEN",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "CTA_LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "CTALABELAR",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "CTA_LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SignupWelcomeContents_KEY",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "IX_SIGNUP_WELCOME_CONTENTS_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SignupWelcomeContents_ISDELETED",
                table: "SIGNUP_WELCOME_CONTENTS",
                newName: "IX_SIGNUP_WELCOME_CONTENTS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "SIGNUP_TRUST_MARKS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SIGNUP_TRUST_MARKS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SIGNUP_TRUST_MARKS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LABELEN",
                table: "SIGNUP_TRUST_MARKS",
                newName: "LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "LABELAR",
                table: "SIGNUP_TRUST_MARKS",
                newName: "LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISREALDATA",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IS_REAL_DATA");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONKEY",
                table: "SIGNUP_TRUST_MARKS",
                newName: "ICON_KEY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_TRUST_MARKS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_TRUST_MARKS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SIGNUP_TRUST_MARKS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_TRUST_MARKS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSETURL",
                table: "SIGNUP_TRUST_MARKS",
                newName: "ASSET_URL");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_SORTORDER",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IX_SIGNUP_TRUST_MARKS_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_KEY",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IX_SIGNUP_TRUST_MARKS_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_ISDELETED",
                table: "SIGNUP_TRUST_MARKS",
                newName: "IX_SIGNUP_TRUST_MARKS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "VALUEJSON",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "VALUE_JSON");

            migrationBuilder.RenameColumn(
                name: "SIGNUPSESSIONREF",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "SIGNUP_SESSION_REF");

            migrationBuilder.RenameColumn(
                name: "QUESTIONKEY",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "QUESTION_KEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ANSWEREDAT",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "ANSWERED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_SIGNUPSESSIONREF_QUESTIONKEY",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF_QUESTION_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_SIGNUPSESSIONREF",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_ISDELETED",
                table: "SIGNUP_SESSION_ANSWERS",
                newName: "IX_SIGNUP_SESSION_ANSWERS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISREALDATA",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IS_REAL_DATA");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSETURL",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "ASSET_URL");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_SORTORDER",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IX_SIGNUP_CUSTOMER_LOGOS_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_KEY",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IX_SIGNUP_CUSTOMER_LOGOS_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_ISDELETED",
                table: "SIGNUP_CUSTOMER_LOGOS",
                newName: "IX_SIGNUP_CUSTOMER_LOGOS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONTENTMODE",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "CONTENT_MODE");

            migrationBuilder.RenameIndex(
                name: "IX_SignupContentSettings_KEY",
                table: "SIGNUP_CONTENT_SETTINGS",
                newName: "IX_SIGNUP_CONTENT_SETTINGS_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTTYPE",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "SUBJECT_TYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTRECONCILEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "LAST_RECONCILED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCYKEY",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IDEMPOTENCY_KEY");

            migrationBuilder.RenameColumn(
                name: "GATEWAYTRANSACTIONID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYORDERID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "GATEWAY_ORDER_ID");

            migrationBuilder.RenameColumn(
                name: "FAILUREREASON",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "FAILURE_REASON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCYSTAMP",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "CONCURRENCY_STAMP");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "CHARGESTARTEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "CHARGE_STARTED_AT");

            migrationBuilder.RenameColumn(
                name: "BILLINGPERIODENDUTC",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "BILLING_PERIOD_END_UTC");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTCOUNT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "ATTEMPT_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_TENANTID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_SUBSCRIPTIONID_BILLINGPERIODENDUTC",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_SUBSCRIPTION_ID_BILLING_PERIOD_END_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_ISDELETED",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_IDEMPOTENCYKEY",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_IDEMPOTENCY_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_GATEWAYTRANSACTIONID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_GATEWAYORDERID",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_ORDER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_GATEWAY_STATUS_CHARGESTARTEDAT",
                table: "RECURRING_BILLING_ATTEMPTS",
                newName: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_STATUS_CHARGE_STARTED_AT");

            migrationBuilder.RenameColumn(
                name: "SCOREBONUS",
                table: "RECOMMENDATION_RULES",
                newName: "SCORE_BONUS");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDEDTIERLEVEL",
                table: "RECOMMENDATION_RULES",
                newName: "RECOMMENDED_TIER_LEVEL");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDEDEDITIONID",
                table: "RECOMMENDATION_RULES",
                newName: "RECOMMENDED_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "REASONEN",
                table: "RECOMMENDATION_RULES",
                newName: "REASON_EN");

            migrationBuilder.RenameColumn(
                name: "REASONAR",
                table: "RECOMMENDATION_RULES",
                newName: "REASON_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "RECOMMENDATION_RULES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "RECOMMENDATION_RULES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "RECOMMENDATION_RULES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "RECOMMENDATION_RULES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "RECOMMENDATION_RULES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITIONCATEGORYID",
                table: "RECOMMENDATION_RULES",
                newName: "EDITION_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "RECOMMENDATION_RULES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "RECOMMENDATION_RULES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "RECOMMENDATION_RULES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "RECOMMENDATION_RULES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONDITIONJSON",
                table: "RECOMMENDATION_RULES",
                newName: "CONDITION_JSON");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_RECOMMENDEDEDITIONID",
                table: "RECOMMENDATION_RULES",
                newName: "IX_RECOMMENDATION_RULES_RECOMMENDED_EDITION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_PRIORITY",
                table: "RECOMMENDATION_RULES",
                newName: "IX_RECOMMENDATION_RULES_PRIORITY");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_ISDELETED",
                table: "RECOMMENDATION_RULES",
                newName: "IX_RECOMMENDATION_RULES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_EDITIONCATEGORYID",
                table: "RECOMMENDATION_RULES",
                newName: "IX_RECOMMENDATION_RULES_EDITION_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "QUOTA_COUNTERS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "RESOURCETYPE",
                table: "QUOTA_COUNTERS",
                newName: "RESOURCE_TYPE");

            migrationBuilder.RenameColumn(
                name: "POOLROOTTENANTID",
                table: "QUOTA_COUNTERS",
                newName: "POOL_ROOT_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "POOLMAX",
                table: "QUOTA_COUNTERS",
                newName: "POOL_MAX");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "QUOTA_COUNTERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "QUOTA_COUNTERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "QUOTA_COUNTERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "QUOTA_COUNTERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "QUOTA_COUNTERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "QUOTA_COUNTERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "QUOTA_COUNTERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "QUOTA_COUNTERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_TENANTID_RESOURCETYPE",
                table: "QUOTA_COUNTERS",
                newName: "IX_QUOTA_COUNTERS_TENANT_ID_RESOURCE_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_TENANTID",
                table: "QUOTA_COUNTERS",
                newName: "IX_QUOTA_COUNTERS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID_RESOURCETYPE_ISDELETED",
                table: "QUOTA_COUNTERS",
                newName: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID_RESOURCE_TYPE_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID",
                table: "QUOTA_COUNTERS",
                newName: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_ISDELETED",
                table: "QUOTA_COUNTERS",
                newName: "IX_QUOTA_COUNTERS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PROMOTION_REDEMPTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REDEEMEDAT",
                table: "PROMOTION_REDEMPTIONS",
                newName: "REDEEMED_AT");

            migrationBuilder.RenameColumn(
                name: "PROMOTIONID",
                table: "PROMOTION_REDEMPTIONS",
                newName: "PROMOTION_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EMAILHASH",
                table: "PROMOTION_REDEMPTIONS",
                newName: "EMAIL_HASH");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PROMOTION_REDEMPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PROMOTION_REDEMPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_TENANTID",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IX_PROMOTION_REDEMPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_REDEEMEDAT",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IX_PROMOTION_REDEMPTIONS_REDEEMED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_PROMOTIONID_EMAILHASH",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID_EMAIL_HASH");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_PROMOTIONID",
                table: "PROMOTION_REDEMPTIONS",
                newName: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID");

            migrationBuilder.RenameColumn(
                name: "TEAMSIZE",
                table: "PLATFORM_LEADS",
                newName: "TEAM_SIZE");

            migrationBuilder.RenameColumn(
                name: "REQUESTEDAT",
                table: "PLATFORM_LEADS",
                newName: "REQUESTED_AT");

            migrationBuilder.RenameColumn(
                name: "PRIMARYPRIORITY",
                table: "PLATFORM_LEADS",
                newName: "PRIMARY_PRIORITY");

            migrationBuilder.RenameColumn(
                name: "PARENTLEADID",
                table: "PLATFORM_LEADS",
                newName: "PARENT_LEAD_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLATFORM_LEADS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLATFORM_LEADS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLATFORM_LEADS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLATFORM_LEADS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITIONKEY",
                table: "PLATFORM_LEADS",
                newName: "EDITION_KEY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLATFORM_LEADS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLATFORM_LEADS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLATFORM_LEADS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLATFORM_LEADS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONVERTEDTOTENANTID",
                table: "PLATFORM_LEADS",
                newName: "CONVERTED_TO_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "CONVERTEDAT",
                table: "PLATFORM_LEADS",
                newName: "CONVERTED_AT");

            migrationBuilder.RenameColumn(
                name: "CONTACTNAME",
                table: "PLATFORM_LEADS",
                newName: "CONTACT_NAME");

            migrationBuilder.RenameColumn(
                name: "COMPANYNAME",
                table: "PLATFORM_LEADS",
                newName: "COMPANY_NAME");

            migrationBuilder.RenameColumn(
                name: "BUSINESSTYPE",
                table: "PLATFORM_LEADS",
                newName: "BUSINESS_TYPE");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDTOADMINID",
                table: "PLATFORM_LEADS",
                newName: "ASSIGNED_TO_ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_STATUS",
                table: "PLATFORM_LEADS",
                newName: "IX_PLATFORM_LEADS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_REQUESTEDAT",
                table: "PLATFORM_LEADS",
                newName: "IX_PLATFORM_LEADS_REQUESTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_PARENTLEADID",
                table: "PLATFORM_LEADS",
                newName: "IX_PLATFORM_LEADS_PARENT_LEAD_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_EMAIL_COMPANYNAME_REQUESTEDAT",
                table: "PLATFORM_LEADS",
                newName: "IX_PLATFORM_LEADS_EMAIL_COMPANY_NAME_REQUESTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_EMAIL",
                table: "PLATFORM_LEADS",
                newName: "IX_PLATFORM_LEADS_EMAIL");

            migrationBuilder.RenameColumn(
                name: "USERSUBSCRIPTIONID",
                table: "PLATFORM_COMMISSIONS",
                newName: "USER_SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTSTRIPEACCOUNTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "TENANT_STRIPE_ACCOUNT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPETRANSFERID",
                table: "PLATFORM_COMMISSIONS",
                newName: "STRIPE_TRANSFER_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEPAYMENTINTENTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "STRIPE_PAYMENT_INTENT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPECHARGEID",
                table: "PLATFORM_COMMISSIONS",
                newName: "STRIPE_CHARGE_ID");

            migrationBuilder.RenameColumn(
                name: "REFUNDEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "REFUNDED_AT");

            migrationBuilder.RenameColumn(
                name: "REFUNDEDAMOUNT",
                table: "PLATFORM_COMMISSIONS",
                newName: "REFUNDED_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "NETAMOUNT",
                table: "PLATFORM_COMMISSIONS",
                newName: "NET_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PLATFORM_COMMISSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PLATFORM_COMMISSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PLATFORM_COMMISSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GROSSAMOUNT",
                table: "PLATFORM_COMMISSIONS",
                newName: "GROSS_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PLATFORM_COMMISSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PLATFORM_COMMISSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONRATE",
                table: "PLATFORM_COMMISSIONS",
                newName: "COMMISSION_RATE");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONAMOUNT",
                table: "PLATFORM_COMMISSIONS",
                newName: "COMMISSION_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "COLLECTEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "COLLECTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_USERSUBSCRIPTIONID",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_USER_SUBSCRIPTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_TENANTSTRIPEACCOUNTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_TENANTID_CREATEDAT",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_TENANT_ID_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_TENANTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_STRIPEPAYMENTINTENTID",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_STRIPE_PAYMENT_INTENT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_STATUS",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_ISDELETED",
                table: "PLATFORM_COMMISSIONS",
                newName: "IX_PLATFORM_COMMISSIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEPAYMENTINTENTID",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "STRIPE_PAYMENT_INTENT_ID");

            migrationBuilder.RenameColumn(
                name: "SESSIONID",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "SESSION_ID");

            migrationBuilder.RenameColumn(
                name: "PAYMENTGATEWAY",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "PAYMENT_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONTACTEMAIL",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "CONTACT_EMAIL");

            migrationBuilder.RenameColumn(
                name: "COMPANYNAME",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "COMPANY_NAME");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_STATUS_MODIFIEDAT_CREATEDAT",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IX_PENDING_SIGNUP_SESSIONS_STATUS_MODIFIED_AT_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_STATUS_EXPIRESAT_ISDELETED",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IX_PENDING_SIGNUP_SESSIONS_STATUS_EXPIRES_AT_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_SESSIONID",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IX_PENDING_SIGNUP_SESSIONS_SESSION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_ISDELETED",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IX_PENDING_SIGNUP_SESSIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_CONTACTEMAIL",
                table: "PENDING_SIGNUP_SESSIONS",
                newName: "IX_PENDING_SIGNUP_SESSIONS_CONTACT_EMAIL");

            migrationBuilder.RenameColumn(
                name: "SAFEMETADATAJSON",
                table: "PAYMOB_EVENT_LOGS",
                newName: "SAFE_METADATA_JSON");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDAT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "PROCESSED_AT");

            migrationBuilder.RenameColumn(
                name: "PAYMOBEVENTID",
                table: "PAYMOB_EVENT_LOGS",
                newName: "PAYMOB_EVENT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PAYMOB_EVENT_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PAYMOB_EVENT_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PAYMOB_EVENT_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENTTYPE",
                table: "PAYMOB_EVENT_LOGS",
                newName: "EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "PAYMOB_EVENT_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PAYMOB_EVENT_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PAYMOB_EVENT_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTCOUNT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "ATTEMPT_COUNT");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_STATUS_PROCESSEDAT",
                table: "PAYMOB_EVENT_LOGS",
                newName: "IX_PAYMOB_EVENT_LOGS_STATUS_PROCESSED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_PAYMOBEVENTID",
                table: "PAYMOB_EVENT_LOGS",
                newName: "IX_PAYMOB_EVENT_LOGS_PAYMOB_EVENT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_ISDELETED",
                table: "PAYMOB_EVENT_LOGS",
                newName: "IX_PAYMOB_EVENT_LOGS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REFUNDEDAT",
                table: "PAYMENT_TRANSACTIONS",
                newName: "REFUNDED_AT");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDAT",
                table: "PAYMENT_TRANSACTIONS",
                newName: "PROCESSED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PAYMENT_TRANSACTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PAYMENT_TRANSACTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICEID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYTRANSACTIONID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYRESPONSE",
                table: "PAYMENT_TRANSACTIONS",
                newName: "GATEWAY_RESPONSE");

            migrationBuilder.RenameColumn(
                name: "GATEWAYCUSTOMERID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "GATEWAY_CUSTOMER_ID");

            migrationBuilder.RenameColumn(
                name: "FAILUREREASON",
                table: "PAYMENT_TRANSACTIONS",
                newName: "FAILURE_REASON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PAYMENT_TRANSACTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PAYMENT_TRANSACTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PAYMENT_TRANSACTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PAYMENT_TRANSACTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_TENANTID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IX_PAYMENT_TRANSACTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_STATUS",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IX_PAYMENT_TRANSACTIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_ISDELETED",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IX_PAYMENT_TRANSACTIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_INVOICEID",
                table: "PAYMENT_TRANSACTIONS",
                newName: "IX_PAYMENT_TRANSACTIONS_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "OVERRIDEID",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "OVERRIDE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "AMOUNTUSD",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "AMOUNT_USD");

            migrationBuilder.RenameIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "IX_OVERRIDE_COST_ADJUSTMENTS_OVERRIDE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_OverrideCostAdjustments_ISDELETED",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "IX_OVERRIDE_COST_ADJUSTMENTS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "RESOLVEDBY",
                table: "OPERATIONAL_ALERTS",
                newName: "RESOLVED_BY");

            migrationBuilder.RenameColumn(
                name: "RESOLVEDAT",
                table: "OPERATIONAL_ALERTS",
                newName: "RESOLVED_AT");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDEDACTION",
                table: "OPERATIONAL_ALERTS",
                newName: "RECOMMENDED_ACTION");

            migrationBuilder.RenameColumn(
                name: "PAYLOADJSON",
                table: "OPERATIONAL_ALERTS",
                newName: "PAYLOAD_JSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "OPERATIONAL_ALERTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "OPERATIONAL_ALERTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "OPERATIONAL_ALERTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "OPERATIONAL_ALERTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "OPERATIONAL_ALERTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "OPERATIONAL_ALERTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "OPERATIONAL_ALERTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "OPERATIONAL_ALERTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_TYPE",
                table: "OPERATIONAL_ALERTS",
                newName: "IX_OPERATIONAL_ALERTS_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_STATUS",
                table: "OPERATIONAL_ALERTS",
                newName: "IX_OPERATIONAL_ALERTS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_SEVERITY",
                table: "OPERATIONAL_ALERTS",
                newName: "IX_OPERATIONAL_ALERTS_SEVERITY");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_CREATEDAT",
                table: "OPERATIONAL_ALERTS",
                newName: "IX_OPERATIONAL_ALERTS_CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "ONBOARDING_QUESTIONS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "QUESTIONTYPE",
                table: "ONBOARDING_QUESTIONS",
                newName: "QUESTION_TYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ONBOARDING_QUESTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ONBOARDING_QUESTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MINSELECTIONS",
                table: "ONBOARDING_QUESTIONS",
                newName: "MIN_SELECTIONS");

            migrationBuilder.RenameColumn(
                name: "MAXSELECTIONS",
                table: "ONBOARDING_QUESTIONS",
                newName: "MAX_SELECTIONS");

            migrationBuilder.RenameColumn(
                name: "LABELEN",
                table: "ONBOARDING_QUESTIONS",
                newName: "LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "LABELAR",
                table: "ONBOARDING_QUESTIONS",
                newName: "LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "ONBOARDING_QUESTIONS",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISREQUIRED",
                table: "ONBOARDING_QUESTIONS",
                newName: "IS_REQUIRED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ONBOARDING_QUESTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ONBOARDING_QUESTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONKEY",
                table: "ONBOARDING_QUESTIONS",
                newName: "ICON_KEY");

            migrationBuilder.RenameColumn(
                name: "HINTEN",
                table: "ONBOARDING_QUESTIONS",
                newName: "HINT_EN");

            migrationBuilder.RenameColumn(
                name: "HINTAR",
                table: "ONBOARDING_QUESTIONS",
                newName: "HINT_AR");

            migrationBuilder.RenameColumn(
                name: "EDITIONCATEGORYID",
                table: "ONBOARDING_QUESTIONS",
                newName: "EDITION_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "DEPENDSONQUESTIONKEY",
                table: "ONBOARDING_QUESTIONS",
                newName: "DEPENDS_ON_QUESTION_KEY");

            migrationBuilder.RenameColumn(
                name: "DEPENDSONANSWERVALUE",
                table: "ONBOARDING_QUESTIONS",
                newName: "DEPENDS_ON_ANSWER_VALUE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ONBOARDING_QUESTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ONBOARDING_QUESTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ONBOARDING_QUESTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ONBOARDING_QUESTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_SORTORDER",
                table: "ONBOARDING_QUESTIONS",
                newName: "IX_ONBOARDING_QUESTIONS_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_KEY",
                table: "ONBOARDING_QUESTIONS",
                newName: "IX_ONBOARDING_QUESTIONS_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_ISDELETED",
                table: "ONBOARDING_QUESTIONS",
                newName: "IX_ONBOARDING_QUESTIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_EDITIONCATEGORYID",
                table: "ONBOARDING_QUESTIONS",
                newName: "IX_ONBOARDING_QUESTIONS_EDITION_CATEGORY_ID");

            migrationBuilder.RenameColumn(
                name: "SUBLABELEN",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "SUBLABEL_EN");

            migrationBuilder.RenameColumn(
                name: "SUBLABELAR",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "SUBLABEL_AR");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "SIGNALWEIGHT",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "SIGNAL_WEIGHT");

            migrationBuilder.RenameColumn(
                name: "RELEVANCEBOOST",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "RELEVANCE_BOOST");

            migrationBuilder.RenameColumn(
                name: "ONBOARDINGQUESTIONID",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "ONBOARDING_QUESTION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LABELEN",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "LABELAR",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONKEY",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "ICON_KEY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_SORTORDER",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTIONS_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_ONBOARDINGQUESTIONID_VALUE",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTION_ID_VALUE");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_ISDELETED",
                table: "ONBOARDING_ANSWER_OPTIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTIONS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MATCHVALUESRAW",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "MATCH_VALUES_RAW");

            migrationBuilder.RenameColumn(
                name: "MATCHMODE",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "MATCH_MODE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEPENDSONQUESTIONKEY",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "DEPENDS_ON_QUESTION_KEY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ANSWEROPTIONID",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "ANSWER_OPTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_ISDELETED",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_DEPENDSONQUESTIONKEY",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_DEPENDS_ON_QUESTION_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_ANSWEROPTIONID",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_ANSWER_OPTION_ID");

            migrationBuilder.RenameColumn(
                name: "TEMPLATEKEY",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "TEMPLATE_KEY");

            migrationBuilder.RenameColumn(
                name: "SENTBYADMINNAME",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "SENT_BY_ADMIN_NAME");

            migrationBuilder.RenameColumn(
                name: "SENTBYADMINID",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "SENT_BY_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "SENTAT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "SENT_AT");

            migrationBuilder.RenameColumn(
                name: "SENDERROLE",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "SENDER_ROLE");

            migrationBuilder.RenameColumn(
                name: "RECIPIENTNAME",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "RECIPIENT_NAME");

            migrationBuilder.RenameColumn(
                name: "RECIPIENTEMAIL",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "RECIPIENT_EMAIL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LEADID",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "LEAD_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BODYTEXT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "BODY_TEXT");

            migrationBuilder.RenameColumn(
                name: "BODYHTML",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "BODY_HTML");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_SENTBYADMINID",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "IX_LEAD_COMMUNICATION_LOGS_SENT_BY_ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_SENTAT",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "IX_LEAD_COMMUNICATION_LOGS_SENT_AT");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_LEADID",
                table: "LEAD_COMMUNICATION_LOGS",
                newName: "IX_LEAD_COMMUNICATION_LOGS_LEAD_ID");

            migrationBuilder.RenameColumn(
                name: "TOSTATUS",
                table: "LEAD_ACTIVITIES",
                newName: "TO_STATUS");

            migrationBuilder.RenameColumn(
                name: "OCCURREDAT",
                table: "LEAD_ACTIVITIES",
                newName: "OCCURRED_AT");

            migrationBuilder.RenameColumn(
                name: "LEADID",
                table: "LEAD_ACTIVITIES",
                newName: "LEAD_ID");

            migrationBuilder.RenameColumn(
                name: "FROMSTATUS",
                table: "LEAD_ACTIVITIES",
                newName: "FROM_STATUS");

            migrationBuilder.RenameColumn(
                name: "ACTORNAME",
                table: "LEAD_ACTIVITIES",
                newName: "ACTOR_NAME");

            migrationBuilder.RenameColumn(
                name: "ACTORADMINID",
                table: "LEAD_ACTIVITIES",
                newName: "ACTOR_ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_LeadActivities_LEADID_OCCURREDAT",
                table: "LEAD_ACTIVITIES",
                newName: "IX_LEAD_ACTIVITIES_LEAD_ID_OCCURRED_AT");

            migrationBuilder.RenameColumn(
                name: "UNITPRICE",
                table: "INVOICE_LINE_ITEMS",
                newName: "UNIT_PRICE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "INVOICE_LINE_ITEMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "INVOICE_LINE_ITEMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "INVOICE_LINE_ITEMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "INVOICE_LINE_ITEMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICEID",
                table: "INVOICE_LINE_ITEMS",
                newName: "INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "INVOICE_LINE_ITEMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "INVOICE_LINE_ITEMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "INVOICE_LINE_ITEMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "INVOICE_LINE_ITEMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_InvoiceLineItems_ISDELETED",
                table: "INVOICE_LINE_ITEMS",
                newName: "IX_INVOICE_LINE_ITEMS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_InvoiceLineItems_INVOICEID",
                table: "INVOICE_LINE_ITEMS",
                newName: "IX_INVOICE_LINE_ITEMS_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTVERIFIEDAT",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "LAST_VERIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GATEWAYPRODUCTID",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "GATEWAY_PRODUCT_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYPLANID",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "GATEWAY_PLAN_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYMETADATA",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "GATEWAY_METADATA");

            migrationBuilder.RenameColumn(
                name: "EDITIONPRICEID",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "EDITION_PRICE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_GATEWAYPRODUCTID",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PRODUCT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_GATEWAYPLANID",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PLAN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_EDITIONPRICEID_GATEWAY",
                table: "GATEWAY_PRICE_MAPPINGS",
                newName: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "VERSIONNUMBER",
                table: "EDITION_VERSIONS",
                newName: "VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "SCHEDULEDAT",
                table: "EDITION_VERSIONS",
                newName: "SCHEDULED_AT");

            migrationBuilder.RenameColumn(
                name: "ROLLOUTSTRATEGY",
                table: "EDITION_VERSIONS",
                newName: "ROLLOUT_STRATEGY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDBY",
                table: "EDITION_VERSIONS",
                newName: "PUBLISHED_BY");

            migrationBuilder.RenameColumn(
                name: "PRICINGSNAPSHOTJSON",
                table: "EDITION_VERSIONS",
                newName: "PRICING_SNAPSHOT_JSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITION_VERSIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITION_VERSIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITION_VERSIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITION_VERSIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATUREVALUESJSON",
                table: "EDITION_VERSIONS",
                newName: "FEATURE_VALUES_JSON");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "EDITION_VERSIONS",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITION_VERSIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITION_VERSIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITION_VERSIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITION_VERSIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "EDITION_VERSIONS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "CHANGENOTES",
                table: "EDITION_VERSIONS",
                newName: "CHANGE_NOTES");

            migrationBuilder.RenameColumn(
                name: "CANCELEDAT",
                table: "EDITION_VERSIONS",
                newName: "CANCELED_AT");

            migrationBuilder.RenameColumn(
                name: "CANARYPERCENTAGE",
                table: "EDITION_VERSIONS",
                newName: "CANARY_PERCENTAGE");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_STATUS",
                table: "EDITION_VERSIONS",
                newName: "IX_EDITION_VERSIONS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_ISDELETED",
                table: "EDITION_VERSIONS",
                newName: "IX_EDITION_VERSIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_EDITIONID_VERSIONNUMBER",
                table: "EDITION_VERSIONS",
                newName: "IX_EDITION_VERSIONS_EDITION_ID_VERSION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "VALIDUNTIL",
                table: "EDITION_PROMOTIONS",
                newName: "VALID_UNTIL");

            migrationBuilder.RenameColumn(
                name: "VALIDFROM",
                table: "EDITION_PROMOTIONS",
                newName: "VALID_FROM");

            migrationBuilder.RenameColumn(
                name: "SYNCSTATUS",
                table: "EDITION_PROMOTIONS",
                newName: "SYNC_STATUS");

            migrationBuilder.RenameColumn(
                name: "SYNCERROR",
                table: "EDITION_PROMOTIONS",
                newName: "SYNC_ERROR");

            migrationBuilder.RenameColumn(
                name: "STRIPEPROMOTIONCODEID",
                table: "EDITION_PROMOTIONS",
                newName: "STRIPE_PROMOTION_CODE_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPECOUPONID",
                table: "EDITION_PROMOTIONS",
                newName: "STRIPE_COUPON_ID");

            migrationBuilder.RenameColumn(
                name: "REQUIRESCODE",
                table: "EDITION_PROMOTIONS",
                newName: "REQUIRES_CODE");

            migrationBuilder.RenameColumn(
                name: "PROMOCODE",
                table: "EDITION_PROMOTIONS",
                newName: "PROMO_CODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITION_PROMOTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITION_PROMOTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXREDEMPTIONS",
                table: "EDITION_PROMOTIONS",
                newName: "MAX_REDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "LASTSYNCEDAT",
                table: "EDITION_PROMOTIONS",
                newName: "LAST_SYNCED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITION_PROMOTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITION_PROMOTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIRSTTIMEONLY",
                table: "EDITION_PROMOTIONS",
                newName: "FIRST_TIME_ONLY");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "EDITION_PROMOTIONS",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DURATIONTYPE",
                table: "EDITION_PROMOTIONS",
                newName: "DURATION_TYPE");

            migrationBuilder.RenameColumn(
                name: "DURATIONMONTHS",
                table: "EDITION_PROMOTIONS",
                newName: "DURATION_MONTHS");

            migrationBuilder.RenameColumn(
                name: "DURATIONDAYS",
                table: "EDITION_PROMOTIONS",
                newName: "DURATION_DAYS");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTVALUE",
                table: "EDITION_PROMOTIONS",
                newName: "DISCOUNT_VALUE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNTCURRENCY",
                table: "EDITION_PROMOTIONS",
                newName: "DISCOUNT_CURRENCY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITION_PROMOTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITION_PROMOTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CURRENTREDEMPTIONS",
                table: "EDITION_PROMOTIONS",
                newName: "CURRENT_REDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITION_PROMOTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITION_PROMOTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "APPLICABLECYCLE",
                table: "EDITION_PROMOTIONS",
                newName: "APPLICABLE_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_SYNCSTATUS",
                table: "EDITION_PROMOTIONS",
                newName: "IX_EDITION_PROMOTIONS_SYNC_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_STRIPECOUPONID",
                table: "EDITION_PROMOTIONS",
                newName: "IX_EDITION_PROMOTIONS_STRIPE_COUPON_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_ISDELETED",
                table: "EDITION_PROMOTIONS",
                newName: "IX_EDITION_PROMOTIONS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_ISACTIVE",
                table: "EDITION_PROMOTIONS",
                newName: "IX_EDITION_PROMOTIONS_IS_ACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_EDITIONID",
                table: "EDITION_PROMOTIONS",
                newName: "IX_EDITION_PROMOTIONS_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "STRIPEPRICEID",
                table: "EDITION_PRICES",
                newName: "STRIPE_PRICE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITION_PRICES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITION_PRICES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITION_PRICES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITION_PRICES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "EDITION_PRICES",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITION_PRICES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITION_PRICES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITION_PRICES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITION_PRICES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BILLINGCYCLE",
                table: "EDITION_PRICES",
                newName: "BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_ISDELETED",
                table: "EDITION_PRICES",
                newName: "IX_EDITION_PRICES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_EDITIONID_CURRENCY_BILLINGCYCLE",
                table: "EDITION_PRICES",
                newName: "IX_EDITION_PRICES_EDITION_ID_CURRENCY_BILLING_CYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_EDITIONID",
                table: "EDITION_PRICES",
                newName: "IX_EDITION_PRICES_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITION_FEATURES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITION_FEATURES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISHIGHLIGHT",
                table: "EDITION_FEATURES",
                newName: "IS_HIGHLIGHT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITION_FEATURES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITION_FEATURES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HIGHLIGHTORDER",
                table: "EDITION_FEATURES",
                newName: "HIGHLIGHT_ORDER");

            migrationBuilder.RenameColumn(
                name: "FEATUREID",
                table: "EDITION_FEATURES",
                newName: "FEATURE_ID");

            migrationBuilder.RenameColumn(
                name: "EDITIONID",
                table: "EDITION_FEATURES",
                newName: "EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "DISPLAYLABELEN",
                table: "EDITION_FEATURES",
                newName: "DISPLAY_LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYLABELAR",
                table: "EDITION_FEATURES",
                newName: "DISPLAY_LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITION_FEATURES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITION_FEATURES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITION_FEATURES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITION_FEATURES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_ISDELETED",
                table: "EDITION_FEATURES",
                newName: "IX_EDITION_FEATURES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_FEATUREID",
                table: "EDITION_FEATURES",
                newName: "IX_EDITION_FEATURES_FEATURE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_EDITIONID_FEATUREID",
                table: "EDITION_FEATURES",
                newName: "IX_EDITION_FEATURES_EDITION_ID_FEATURE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_EDITIONID",
                table: "EDITION_FEATURES",
                newName: "IX_EDITION_FEATURES_EDITION_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "EDITION_CATEGORIES",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EDITION_CATEGORIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EDITION_CATEGORIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSYSTEM",
                table: "EDITION_CATEGORIES",
                newName: "IS_SYSTEM");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EDITION_CATEGORIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EDITION_CATEGORIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICONKEY",
                table: "EDITION_CATEGORIES",
                newName: "ICON_KEY");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEEN",
                table: "EDITION_CATEGORIES",
                newName: "DISPLAY_NAME_EN");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAMEAR",
                table: "EDITION_CATEGORIES",
                newName: "DISPLAY_NAME_AR");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "EDITION_CATEGORIES",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EDITION_CATEGORIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EDITION_CATEGORIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EDITION_CATEGORIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EDITION_CATEGORIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_SORTORDER",
                table: "EDITION_CATEGORIES",
                newName: "IX_EDITION_CATEGORIES_SORT_ORDER");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_NAME",
                table: "EDITION_CATEGORIES",
                newName: "IX_EDITION_CATEGORIES_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_ISDELETED",
                table: "EDITION_CATEGORIES",
                newName: "IX_EDITION_CATEGORIES_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DUNNING_NOTIFICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "DUNNING_NOTIFICATIONS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "SENTTOEMAIL",
                table: "DUNNING_NOTIFICATIONS",
                newName: "SENT_TO_EMAIL");

            migrationBuilder.RenameColumn(
                name: "SENTAT",
                table: "DUNNING_NOTIFICATIONS",
                newName: "SENT_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DUNNING_NOTIFICATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DUNNING_NOTIFICATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DUNNING_NOTIFICATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DUNNING_NOTIFICATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DUNNING_NOTIFICATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DUNNING_NOTIFICATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DUNNING_NOTIFICATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DUNNING_NOTIFICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GLOBALCOMMISSIONRATE",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "GLOBAL_COMMISSION_RATE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTPAYOUTDELAYDAYS",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "DEFAULT_PAYOUT_DELAY_DAYS");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONNECTENABLED",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "CONNECT_ENABLED");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONINVOICETHRESHOLDAMOUNT",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "COMMISSION_INVOICE_THRESHOLD_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONINVOICEGRACEDAYS",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "COMMISSION_INVOICE_GRACE_DAYS");

            migrationBuilder.RenameIndex(
                name: "IX_ConnectPlatformSettings_ISDELETED",
                table: "CONNECT_PLATFORM_SETTINGS",
                newName: "IX_CONNECT_PLATFORM_SETTINGS_IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "USERSUBSCRIPTIONID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "USER_SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PAYMENTTRANSACTIONID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "PAYMENT_TRANSACTION_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GROSSAMOUNT",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "GROSS_AMOUNT");

            migrationBuilder.RenameColumn(
                name: "GATEWAYTRANSACTIONID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONRATE",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "COMMISSION_RATE");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONINVOICEID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "COMMISSION_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONAMOUNT",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "COMMISSION_AMOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_TENANTID_STATUS",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IX_COMMISSION_LEDGER_ENTRIES_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_STATUS",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IX_COMMISSION_LEDGER_ENTRIES_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_GATEWAYTRANSACTIONID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IX_COMMISSION_LEDGER_ENTRIES_GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID",
                table: "COMMISSION_LEDGER_ENTRIES",
                newName: "IX_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "TOTALCOMMISSION",
                table: "COMMISSION_INVOICES",
                newName: "TOTAL_COMMISSION");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "COMMISSION_INVOICES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SEQUENCENUMBER",
                table: "COMMISSION_INVOICES",
                newName: "SEQUENCE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "PERIODSTART",
                table: "COMMISSION_INVOICES",
                newName: "PERIOD_START");

            migrationBuilder.RenameColumn(
                name: "PERIODEND",
                table: "COMMISSION_INVOICES",
                newName: "PERIOD_END");

            migrationBuilder.RenameColumn(
                name: "PAIDAT",
                table: "COMMISSION_INVOICES",
                newName: "PAID_AT");

            migrationBuilder.RenameColumn(
                name: "NEXTRETRYAT",
                table: "COMMISSION_INVOICES",
                newName: "NEXT_RETRY_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "COMMISSION_INVOICES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "COMMISSION_INVOICES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTCHARGEFAILUREREASON",
                table: "COMMISSION_INVOICES",
                newName: "LAST_CHARGE_FAILURE_REASON");

            migrationBuilder.RenameColumn(
                name: "LASTCHARGEATTEMPTAT",
                table: "COMMISSION_INVOICES",
                newName: "LAST_CHARGE_ATTEMPT_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "COMMISSION_INVOICES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "COMMISSION_INVOICES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICENUMBER",
                table: "COMMISSION_INVOICES",
                newName: "INVOICE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "DUEDATE",
                table: "COMMISSION_INVOICES",
                newName: "DUE_DATE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "COMMISSION_INVOICES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "COMMISSION_INVOICES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "COMMISSION_INVOICES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "COMMISSION_INVOICES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CHARGEGATEWAYTXID",
                table: "COMMISSION_INVOICES",
                newName: "CHARGE_GATEWAY_TX_ID");

            migrationBuilder.RenameColumn(
                name: "CHARGEGATEWAY",
                table: "COMMISSION_INVOICES",
                newName: "CHARGE_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "AUTOCHARGEATTEMPTS",
                table: "COMMISSION_INVOICES",
                newName: "AUTO_CHARGE_ATTEMPTS");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_TENANTID_STATUS",
                table: "COMMISSION_INVOICES",
                newName: "IX_COMMISSION_INVOICES_TENANT_ID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_STATUS_NEXTRETRYAT",
                table: "COMMISSION_INVOICES",
                newName: "IX_COMMISSION_INVOICES_STATUS_NEXT_RETRY_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_INVOICENUMBER",
                table: "COMMISSION_INVOICES",
                newName: "IX_COMMISSION_INVOICES_INVOICE_NUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTRECONCILEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "LAST_RECONCILED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCYKEY",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IDEMPOTENCY_KEY");

            migrationBuilder.RenameColumn(
                name: "GATEWAYTRANSACTIONID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYORDERID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "GATEWAY_ORDER_ID");

            migrationBuilder.RenameColumn(
                name: "FAILUREREASON",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "FAILURE_REASON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCYSTAMP",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "CONCURRENCY_STAMP");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "COMMISSIONINVOICEID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "COMMISSION_INVOICE_ID");

            migrationBuilder.RenameColumn(
                name: "CHARGESTARTEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "CHARGE_STARTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_TENANTID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_STATUS_CHARGESTARTEDAT",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_STATUS_CHARGE_STARTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_ISDELETED",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_IDEMPOTENCYKEY",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_IDEMPOTENCY_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_GATEWAYTRANSACTIONID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_TRANSACTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_GATEWAYORDERID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_ORDER_ID");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_COMMISSIONINVOICEID_SEQUENCE",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "IX_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICE_ID_SEQUENCE");

            migrationBuilder.RenameColumn(
                name: "USERLOGINCOUNT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "USER_LOGIN_COUNT");

            migrationBuilder.RenameColumn(
                name: "TRIALSUBSCRIPTIONS",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "TRIAL_SUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "TRIALCONVERSIONS",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "TRIAL_CONVERSIONS");

            migrationBuilder.RenameColumn(
                name: "TOTALUSERCOUNT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "TOTAL_USER_COUNT");

            migrationBuilder.RenameColumn(
                name: "TOTALREVENUE",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "TOTAL_REVENUE");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSHEALTHSCORE",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "PREVIOUS_HEALTH_SCORE");

            migrationBuilder.RenameColumn(
                name: "NEWSUBSCRIPTIONS",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "NEW_SUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "MRRSTART",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_START");

            migrationBuilder.RenameColumn(
                name: "MRRREACTIVATION",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_REACTIVATION");

            migrationBuilder.RenameColumn(
                name: "MRRNEW",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_NEW");

            migrationBuilder.RenameColumn(
                name: "MRREXPANSION",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_EXPANSION");

            migrationBuilder.RenameColumn(
                name: "MRREND",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_END");

            migrationBuilder.RenameColumn(
                name: "MRRCONTRACTION",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_CONTRACTION");

            migrationBuilder.RenameColumn(
                name: "MRRCHURN",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MRR_CHURN");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "HEALTHSCORE",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "HEALTH_SCORE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CHURNEDSUBSCRIPTIONS",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "CHURNED_SUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "ATRISKNOTIFIED",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "AT_RISK_NOTIFIED");

            migrationBuilder.RenameColumn(
                name: "APICALLCOUNT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "API_CALL_COUNT");

            migrationBuilder.RenameColumn(
                name: "ADMINLOGINCOUNT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "ADMIN_LOGIN_COUNT");

            migrationBuilder.RenameColumn(
                name: "ACTIVEUSERCOUNT",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "ACTIVE_USER_COUNT");

            migrationBuilder.RenameColumn(
                name: "ACTIVESUBSCRIPTIONS",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "ACTIVE_SUBSCRIPTIONS");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_TENANTID_MONTH",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID_MONTH");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_TENANTID",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_MONTH",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IX_ANALYTICS_SNAPSHOTS_MONTH");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_ISDELETED",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IX_ANALYTICS_SNAPSHOTS_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_HEALTHSCORE",
                table: "ANALYTICS_SNAPSHOTS",
                newName: "IX_ANALYTICS_SNAPSHOTS_HEALTH_SCORE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTSENTAT",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "LAST_SENT_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "INCLUDETENANTBREAKDOWN",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "INCLUDE_TENANT_BREAKDOWN");

            migrationBuilder.RenameColumn(
                name: "INCLUDEHEALTHSCORES",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "INCLUDE_HEALTH_SCORES");

            migrationBuilder.RenameColumn(
                name: "INCLUDEFORECASTING",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "INCLUDE_FORECASTING");

            migrationBuilder.RenameColumn(
                name: "INCLUDECOHORTANALYSIS",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "INCLUDE_COHORT_ANALYSIS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ADMINID",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_ISDELETED",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IX_ANALYTICS_REPORT_PREFERENCES_IS_DELETED");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_CADENCE",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IX_ANALYTICS_REPORT_PREFERENCES_CADENCE");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_ADMINID",
                table: "ANALYTICS_REPORT_PREFERENCES",
                newName: "IX_ANALYTICS_REPORT_PREFERENCES_ADMIN_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INVOICES",
                table: "INVOICES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FEATURES",
                table: "FEATURES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITIONS",
                table: "EDITIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_USER_SUBSCRIPTIONS",
                table: "USER_SUBSCRIPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TRIAL_SNAPSHOTS",
                table: "TRIAL_SNAPSHOTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TRIAL_NOTIFICATIONS",
                table: "TRIAL_NOTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_SUBSCRIPTIONS",
                table: "TENANT_SUBSCRIPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_STRIPE_ACCOUNTS",
                table: "TENANT_STRIPE_ACCOUNTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PLAN_VERSIONS",
                table: "TENANT_PLAN_VERSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PLANS",
                table: "TENANT_PLANS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PLAN_PROMOTIONS",
                table: "TENANT_PLAN_PROMOTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PLAN_PRICES",
                table: "TENANT_PLAN_PRICES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PLAN_FEATURES",
                table: "TENANT_PLAN_FEATURES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_PAYMENT_GATEWAYS",
                table: "TENANT_PAYMENT_GATEWAYS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_FEATURE_OVERRIDES",
                table: "TENANT_FEATURE_OVERRIDES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TENANT_FEATURE_DEFINITIONS",
                table: "TENANT_FEATURE_DEFINITIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_STRIPE_EVENT_LOGS",
                table: "STRIPE_EVENT_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_WELCOME_CONTENTS",
                table: "SIGNUP_WELCOME_CONTENTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_TRUST_MARKS",
                table: "SIGNUP_TRUST_MARKS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_SESSION_ANSWERS",
                table: "SIGNUP_SESSION_ANSWERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_CUSTOMER_LOGOS",
                table: "SIGNUP_CUSTOMER_LOGOS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SIGNUP_CONTENT_SETTINGS",
                table: "SIGNUP_CONTENT_SETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RECURRING_BILLING_ATTEMPTS",
                table: "RECURRING_BILLING_ATTEMPTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RECOMMENDATION_RULES",
                table: "RECOMMENDATION_RULES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QUOTA_COUNTERS",
                table: "QUOTA_COUNTERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PROMOTION_REDEMPTIONS",
                table: "PROMOTION_REDEMPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLATFORM_LEADS",
                table: "PLATFORM_LEADS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PLATFORM_COMMISSIONS",
                table: "PLATFORM_COMMISSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PENDING_SIGNUP_SESSIONS",
                table: "PENDING_SIGNUP_SESSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PAYMOB_EVENT_LOGS",
                table: "PAYMOB_EVENT_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PAYMENT_TRANSACTIONS",
                table: "PAYMENT_TRANSACTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OVERRIDE_COST_ADJUSTMENTS",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OPERATIONAL_ALERTS",
                table: "OPERATIONAL_ALERTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ONBOARDING_QUESTIONS",
                table: "ONBOARDING_QUESTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ONBOARDING_ANSWER_OPTIONS",
                table: "ONBOARDING_ANSWER_OPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ONBOARDING_ANSWER_OPTION_CONDITIONS",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LEAD_COMMUNICATION_LOGS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LEAD_ACTIVITIES",
                table: "LEAD_ACTIVITIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INVOICE_LINE_ITEMS",
                table: "INVOICE_LINE_ITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_GATEWAY_PRICE_MAPPINGS",
                table: "GATEWAY_PRICE_MAPPINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITION_VERSIONS",
                table: "EDITION_VERSIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITION_PROMOTIONS",
                table: "EDITION_PROMOTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITION_PRICES",
                table: "EDITION_PRICES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITION_FEATURES",
                table: "EDITION_FEATURES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EDITION_CATEGORIES",
                table: "EDITION_CATEGORIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DUNNING_NOTIFICATIONS",
                table: "DUNNING_NOTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CONNECT_PLATFORM_SETTINGS",
                table: "CONNECT_PLATFORM_SETTINGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_COMMISSION_LEDGER_ENTRIES",
                table: "COMMISSION_LEDGER_ENTRIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_COMMISSION_INVOICES",
                table: "COMMISSION_INVOICES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_COMMISSION_CHARGE_ATTEMPTS",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ANALYTICS_SNAPSHOTS",
                table: "ANALYTICS_SNAPSHOTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ANALYTICS_REPORT_PREFERENCES",
                table: "ANALYTICS_REPORT_PREFERENCES",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_TRANSACTIONS_GATEWAY_TRANSACTION_ID",
                table: "PAYMENT_TRANSACTIONS",
                column: "GATEWAY_TRANSACTION_ID",
                unique: true,
                filter: "\"GATEWAY_TRANSACTION_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EDITION_PROMOTIONS_EDITION_ID_PROMO_CODE",
                table: "EDITION_PROMOTIONS",
                columns: new[] { "EDITION_ID", "PROMO_CODE" },
                unique: true,
                filter: "\"PROMO_CODE\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                table: "COMMISSION_CHARGE_ATTEMPTS",
                column: "COMMISSION_INVOICE_ID",
                principalTable: "COMMISSION_INVOICES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                table: "COMMISSION_LEDGER_ENTRIES",
                column: "COMMISSION_INVOICE_ID",
                principalTable: "COMMISSION_INVOICES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITION_FEATURES_EDITIONS_EDITION_ID",
                table: "EDITION_FEATURES",
                column: "EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITION_FEATURES_FEATURES_FEATURE_ID",
                table: "EDITION_FEATURES",
                column: "FEATURE_ID",
                principalTable: "FEATURES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITION_PRICES_EDITIONS_EDITION_ID",
                table: "EDITION_PRICES",
                column: "EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITION_PROMOTIONS_EDITIONS_EDITION_ID",
                table: "EDITION_PROMOTIONS",
                column: "EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITION_VERSIONS_EDITIONS_EDITION_ID",
                table: "EDITION_VERSIONS",
                column: "EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITIONS_EDITIONS_FALLBACK_EDITION_ID",
                table: "EDITIONS",
                column: "FALLBACK_EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EDITIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "EDITIONS",
                column: "EDITION_CATEGORY_ID",
                principalTable: "EDITION_CATEGORIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_GATEWAY_PRICE_MAPPINGS_EDITION_PRICES_EDITION_PRICE_ID",
                table: "GATEWAY_PRICE_MAPPINGS",
                column: "EDITION_PRICE_ID",
                principalTable: "EDITION_PRICES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_INVOICE_LINE_ITEMS_INVOICES_INVOICE_ID",
                table: "INVOICE_LINE_ITEMS",
                column: "INVOICE_ID",
                principalTable: "INVOICES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_INVOICES_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "INVOICES",
                column: "SUBSCRIPTION_ID",
                principalTable: "TENANT_SUBSCRIPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LEAD_ACTIVITIES_PLATFORM_LEADS_LEAD_ID",
                table: "LEAD_ACTIVITIES",
                column: "LEAD_ID",
                principalTable: "PLATFORM_LEADS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LEAD_COMMUNICATION_LOGS_PLATFORM_LEADS_LEAD_ID",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "LEAD_ID",
                principalTable: "PLATFORM_LEADS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ONBOARDING_ANSWER_OPTION_CONDITIONS_ONBOARDING_ANSWER_OPTIONS_ANSWER_OPTION_ID",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                column: "ANSWER_OPTION_ID",
                principalTable: "ONBOARDING_ANSWER_OPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTIONS_ONBOARDING_QUESTION_ID",
                table: "ONBOARDING_ANSWER_OPTIONS",
                column: "ONBOARDING_QUESTION_ID",
                principalTable: "ONBOARDING_QUESTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ONBOARDING_QUESTIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "ONBOARDING_QUESTIONS",
                column: "EDITION_CATEGORY_ID",
                principalTable: "EDITION_CATEGORIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_OVERRIDE_COST_ADJUSTMENTS_TENANT_FEATURE_OVERRIDES_OVERRIDE_ID",
                table: "OVERRIDE_COST_ADJUSTMENTS",
                column: "OVERRIDE_ID",
                principalTable: "TENANT_FEATURE_OVERRIDES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PAYMENT_TRANSACTIONS_INVOICES_INVOICE_ID",
                table: "PAYMENT_TRANSACTIONS",
                column: "INVOICE_ID",
                principalTable: "INVOICES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNTS_TENANT_STRIPE_ACCOUNT_ID",
                table: "PLATFORM_COMMISSIONS",
                column: "TENANT_STRIPE_ACCOUNT_ID",
                principalTable: "TENANT_STRIPE_ACCOUNTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PLATFORM_COMMISSIONS_USER_SUBSCRIPTIONS_USER_SUBSCRIPTION_ID",
                table: "PLATFORM_COMMISSIONS",
                column: "USER_SUBSCRIPTION_ID",
                principalTable: "USER_SUBSCRIPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PLATFORM_LEADS_PLATFORM_LEADS_PARENT_LEAD_ID",
                table: "PLATFORM_LEADS",
                column: "PARENT_LEAD_ID",
                principalTable: "PLATFORM_LEADS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PROMOTION_REDEMPTIONS_EDITION_PROMOTIONS_PROMOTION_ID",
                table: "PROMOTION_REDEMPTIONS",
                column: "PROMOTION_ID",
                principalTable: "EDITION_PROMOTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RECOMMENDATION_RULES_EDITIONS_RECOMMENDED_EDITION_ID",
                table: "RECOMMENDATION_RULES",
                column: "RECOMMENDED_EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RECOMMENDATION_RULES_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "RECOMMENDATION_RULES",
                column: "EDITION_CATEGORY_ID",
                principalTable: "EDITION_CATEGORIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_FEATURE_OVERRIDES_FEATURES_FEATURE_ID",
                table: "TENANT_FEATURE_OVERRIDES",
                column: "FEATURE_ID",
                principalTable: "FEATURES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITIONS_TENANT_FEATURE_DEFINITION_ID",
                table: "TENANT_PLAN_FEATURES",
                column: "TENANT_FEATURE_DEFINITION_ID",
                principalTable: "TENANT_FEATURE_DEFINITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLAN_FEATURES_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_FEATURES",
                column: "TENANT_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLAN_PRICES_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_PRICES",
                column: "TENANT_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLAN_PROMOTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_PROMOTIONS",
                column: "TENANT_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLAN_VERSIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_VERSIONS",
                column: "TENANT_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_PLANS_TENANT_PLANS_FALLBACK_PLAN_ID",
                table: "TENANT_PLANS",
                column: "FALLBACK_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_DOWNGRADED_FROM_EDITION_ID",
                table: "TENANT_SUBSCRIPTIONS",
                column: "DOWNGRADED_FROM_EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_EDITION_ID",
                table: "TENANT_SUBSCRIPTIONS",
                column: "EDITION_ID",
                principalTable: "EDITIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TRIAL_SNAPSHOTS_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "TRIAL_SNAPSHOTS",
                column: "SUBSCRIPTION_ID",
                principalTable: "TENANT_SUBSCRIPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_SUBSCRIPTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "USER_SUBSCRIPTIONS",
                column: "TENANT_PLAN_ID",
                principalTable: "TENANT_PLANS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USER_SUBSCRIPTIONS_TENANT_PLAN_PROMOTIONS_PROMOTION_ID",
                table: "USER_SUBSCRIPTIONS",
                column: "PROMOTION_ID",
                principalTable: "TENANT_PLAN_PROMOTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                table: "COMMISSION_CHARGE_ATTEMPTS");

            migrationBuilder.DropForeignKey(
                name: "FK_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICES_COMMISSION_INVOICE_ID",
                table: "COMMISSION_LEDGER_ENTRIES");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITION_FEATURES_EDITIONS_EDITION_ID",
                table: "EDITION_FEATURES");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITION_FEATURES_FEATURES_FEATURE_ID",
                table: "EDITION_FEATURES");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITION_PRICES_EDITIONS_EDITION_ID",
                table: "EDITION_PRICES");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITION_PROMOTIONS_EDITIONS_EDITION_ID",
                table: "EDITION_PROMOTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITION_VERSIONS_EDITIONS_EDITION_ID",
                table: "EDITION_VERSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITIONS_EDITIONS_FALLBACK_EDITION_ID",
                table: "EDITIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_EDITIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "EDITIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_GATEWAY_PRICE_MAPPINGS_EDITION_PRICES_EDITION_PRICE_ID",
                table: "GATEWAY_PRICE_MAPPINGS");

            migrationBuilder.DropForeignKey(
                name: "FK_INVOICE_LINE_ITEMS_INVOICES_INVOICE_ID",
                table: "INVOICE_LINE_ITEMS");

            migrationBuilder.DropForeignKey(
                name: "FK_INVOICES_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "INVOICES");

            migrationBuilder.DropForeignKey(
                name: "FK_LEAD_ACTIVITIES_PLATFORM_LEADS_LEAD_ID",
                table: "LEAD_ACTIVITIES");

            migrationBuilder.DropForeignKey(
                name: "FK_LEAD_COMMUNICATION_LOGS_PLATFORM_LEADS_LEAD_ID",
                table: "LEAD_COMMUNICATION_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_ONBOARDING_ANSWER_OPTION_CONDITIONS_ONBOARDING_ANSWER_OPTIONS_ANSWER_OPTION_ID",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTIONS_ONBOARDING_QUESTION_ID",
                table: "ONBOARDING_ANSWER_OPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_ONBOARDING_QUESTIONS_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "ONBOARDING_QUESTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_OVERRIDE_COST_ADJUSTMENTS_TENANT_FEATURE_OVERRIDES_OVERRIDE_ID",
                table: "OVERRIDE_COST_ADJUSTMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_PAYMENT_TRANSACTIONS_INVOICES_INVOICE_ID",
                table: "PAYMENT_TRANSACTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNTS_TENANT_STRIPE_ACCOUNT_ID",
                table: "PLATFORM_COMMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLATFORM_COMMISSIONS_USER_SUBSCRIPTIONS_USER_SUBSCRIPTION_ID",
                table: "PLATFORM_COMMISSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PLATFORM_LEADS_PLATFORM_LEADS_PARENT_LEAD_ID",
                table: "PLATFORM_LEADS");

            migrationBuilder.DropForeignKey(
                name: "FK_PROMOTION_REDEMPTIONS_EDITION_PROMOTIONS_PROMOTION_ID",
                table: "PROMOTION_REDEMPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_RECOMMENDATION_RULES_EDITIONS_RECOMMENDED_EDITION_ID",
                table: "RECOMMENDATION_RULES");

            migrationBuilder.DropForeignKey(
                name: "FK_RECOMMENDATION_RULES_EDITION_CATEGORIES_EDITION_CATEGORY_ID",
                table: "RECOMMENDATION_RULES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_FEATURE_OVERRIDES_FEATURES_FEATURE_ID",
                table: "TENANT_FEATURE_OVERRIDES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITIONS_TENANT_FEATURE_DEFINITION_ID",
                table: "TENANT_PLAN_FEATURES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLAN_FEATURES_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_FEATURES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLAN_PRICES_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_PRICES");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLAN_PROMOTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_PROMOTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLAN_VERSIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "TENANT_PLAN_VERSIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_PLANS_TENANT_PLANS_FALLBACK_PLAN_ID",
                table: "TENANT_PLANS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_DOWNGRADED_FROM_EDITION_ID",
                table: "TENANT_SUBSCRIPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TENANT_SUBSCRIPTIONS_EDITIONS_EDITION_ID",
                table: "TENANT_SUBSCRIPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_TRIAL_SNAPSHOTS_TENANT_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "TRIAL_SNAPSHOTS");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_SUBSCRIPTIONS_TENANT_PLANS_TENANT_PLAN_ID",
                table: "USER_SUBSCRIPTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_USER_SUBSCRIPTIONS_TENANT_PLAN_PROMOTIONS_PROMOTION_ID",
                table: "USER_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INVOICES",
                table: "INVOICES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FEATURES",
                table: "FEATURES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITIONS",
                table: "EDITIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_USER_SUBSCRIPTIONS",
                table: "USER_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TRIAL_SNAPSHOTS",
                table: "TRIAL_SNAPSHOTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TRIAL_NOTIFICATIONS",
                table: "TRIAL_NOTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_SUBSCRIPTIONS",
                table: "TENANT_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_STRIPE_ACCOUNTS",
                table: "TENANT_STRIPE_ACCOUNTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PLANS",
                table: "TENANT_PLANS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PLAN_VERSIONS",
                table: "TENANT_PLAN_VERSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PLAN_PROMOTIONS",
                table: "TENANT_PLAN_PROMOTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PLAN_PRICES",
                table: "TENANT_PLAN_PRICES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PLAN_FEATURES",
                table: "TENANT_PLAN_FEATURES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_PAYMENT_GATEWAYS",
                table: "TENANT_PAYMENT_GATEWAYS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_FEATURE_OVERRIDES",
                table: "TENANT_FEATURE_OVERRIDES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TENANT_FEATURE_DEFINITIONS",
                table: "TENANT_FEATURE_DEFINITIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_STRIPE_EVENT_LOGS",
                table: "STRIPE_EVENT_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_WELCOME_CONTENTS",
                table: "SIGNUP_WELCOME_CONTENTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_TRUST_MARKS",
                table: "SIGNUP_TRUST_MARKS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_SESSION_ANSWERS",
                table: "SIGNUP_SESSION_ANSWERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_CUSTOMER_LOGOS",
                table: "SIGNUP_CUSTOMER_LOGOS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SIGNUP_CONTENT_SETTINGS",
                table: "SIGNUP_CONTENT_SETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RECURRING_BILLING_ATTEMPTS",
                table: "RECURRING_BILLING_ATTEMPTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RECOMMENDATION_RULES",
                table: "RECOMMENDATION_RULES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_QUOTA_COUNTERS",
                table: "QUOTA_COUNTERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PROMOTION_REDEMPTIONS",
                table: "PROMOTION_REDEMPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLATFORM_LEADS",
                table: "PLATFORM_LEADS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PLATFORM_COMMISSIONS",
                table: "PLATFORM_COMMISSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PENDING_SIGNUP_SESSIONS",
                table: "PENDING_SIGNUP_SESSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PAYMOB_EVENT_LOGS",
                table: "PAYMOB_EVENT_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PAYMENT_TRANSACTIONS",
                table: "PAYMENT_TRANSACTIONS");

            migrationBuilder.DropIndex(
                name: "IX_PAYMENT_TRANSACTIONS_GATEWAY_TRANSACTION_ID",
                table: "PAYMENT_TRANSACTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OVERRIDE_COST_ADJUSTMENTS",
                table: "OVERRIDE_COST_ADJUSTMENTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OPERATIONAL_ALERTS",
                table: "OPERATIONAL_ALERTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ONBOARDING_QUESTIONS",
                table: "ONBOARDING_QUESTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ONBOARDING_ANSWER_OPTIONS",
                table: "ONBOARDING_ANSWER_OPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ONBOARDING_ANSWER_OPTION_CONDITIONS",
                table: "ONBOARDING_ANSWER_OPTION_CONDITIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LEAD_COMMUNICATION_LOGS",
                table: "LEAD_COMMUNICATION_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LEAD_ACTIVITIES",
                table: "LEAD_ACTIVITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INVOICE_LINE_ITEMS",
                table: "INVOICE_LINE_ITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GATEWAY_PRICE_MAPPINGS",
                table: "GATEWAY_PRICE_MAPPINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITION_VERSIONS",
                table: "EDITION_VERSIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITION_PROMOTIONS",
                table: "EDITION_PROMOTIONS");

            migrationBuilder.DropIndex(
                name: "IX_EDITION_PROMOTIONS_EDITION_ID_PROMO_CODE",
                table: "EDITION_PROMOTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITION_PRICES",
                table: "EDITION_PRICES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITION_FEATURES",
                table: "EDITION_FEATURES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EDITION_CATEGORIES",
                table: "EDITION_CATEGORIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DUNNING_NOTIFICATIONS",
                table: "DUNNING_NOTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CONNECT_PLATFORM_SETTINGS",
                table: "CONNECT_PLATFORM_SETTINGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_COMMISSION_LEDGER_ENTRIES",
                table: "COMMISSION_LEDGER_ENTRIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_COMMISSION_INVOICES",
                table: "COMMISSION_INVOICES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_COMMISSION_CHARGE_ATTEMPTS",
                table: "COMMISSION_CHARGE_ATTEMPTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ANALYTICS_SNAPSHOTS",
                table: "ANALYTICS_SNAPSHOTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ANALYTICS_REPORT_PREFERENCES",
                table: "ANALYTICS_REPORT_PREFERENCES");

            migrationBuilder.RenameTable(
                name: "INVOICES",
                newName: "Invoices");

            migrationBuilder.RenameTable(
                name: "FEATURES",
                newName: "Features");

            migrationBuilder.RenameTable(
                name: "EDITIONS",
                newName: "Editions");

            migrationBuilder.RenameTable(
                name: "USER_SUBSCRIPTIONS",
                newName: "UserSubscriptions");

            migrationBuilder.RenameTable(
                name: "TRIAL_SNAPSHOTS",
                newName: "TRIALSNAPSHOTS");

            migrationBuilder.RenameTable(
                name: "TRIAL_NOTIFICATIONS",
                newName: "TrialNotifications");

            migrationBuilder.RenameTable(
                name: "TENANT_SUBSCRIPTIONS",
                newName: "TenantSubscriptions");

            migrationBuilder.RenameTable(
                name: "TENANT_STRIPE_ACCOUNTS",
                newName: "TenantStripeAccounts");

            migrationBuilder.RenameTable(
                name: "TENANT_PLANS",
                newName: "TenantPlans");

            migrationBuilder.RenameTable(
                name: "TENANT_PLAN_VERSIONS",
                newName: "TenantPlanVersions");

            migrationBuilder.RenameTable(
                name: "TENANT_PLAN_PROMOTIONS",
                newName: "TenantPlanPromotions");

            migrationBuilder.RenameTable(
                name: "TENANT_PLAN_PRICES",
                newName: "TenantPlanPrices");

            migrationBuilder.RenameTable(
                name: "TENANT_PLAN_FEATURES",
                newName: "TenantPlanFeatures");

            migrationBuilder.RenameTable(
                name: "TENANT_PAYMENT_GATEWAYS",
                newName: "TenantPaymentGateways");

            migrationBuilder.RenameTable(
                name: "TENANT_FEATURE_OVERRIDES",
                newName: "TenantFeatureOverrides");

            migrationBuilder.RenameTable(
                name: "TENANT_FEATURE_DEFINITIONS",
                newName: "TenantFeatureDefinitions");

            migrationBuilder.RenameTable(
                name: "STRIPE_EVENT_LOGS",
                newName: "StripeEventLogs");

            migrationBuilder.RenameTable(
                name: "SIGNUP_WELCOME_CONTENTS",
                newName: "SignupWelcomeContents");

            migrationBuilder.RenameTable(
                name: "SIGNUP_TRUST_MARKS",
                newName: "SignupTrustMarks");

            migrationBuilder.RenameTable(
                name: "SIGNUP_SESSION_ANSWERS",
                newName: "SignupSessionAnswers");

            migrationBuilder.RenameTable(
                name: "SIGNUP_CUSTOMER_LOGOS",
                newName: "SignupCustomerLogos");

            migrationBuilder.RenameTable(
                name: "SIGNUP_CONTENT_SETTINGS",
                newName: "SignupContentSettings");

            migrationBuilder.RenameTable(
                name: "RECURRING_BILLING_ATTEMPTS",
                newName: "RecurringBillingAttempts");

            migrationBuilder.RenameTable(
                name: "RECOMMENDATION_RULES",
                newName: "RecommendationRules");

            migrationBuilder.RenameTable(
                name: "QUOTA_COUNTERS",
                newName: "QuotaCounters");

            migrationBuilder.RenameTable(
                name: "PROMOTION_REDEMPTIONS",
                newName: "PromotionRedemptions");

            migrationBuilder.RenameTable(
                name: "PLATFORM_LEADS",
                newName: "PlatformLeads");

            migrationBuilder.RenameTable(
                name: "PLATFORM_COMMISSIONS",
                newName: "PlatformCommissions");

            migrationBuilder.RenameTable(
                name: "PENDING_SIGNUP_SESSIONS",
                newName: "PendingSignupSessions");

            migrationBuilder.RenameTable(
                name: "PAYMOB_EVENT_LOGS",
                newName: "PaymobEventLogs");

            migrationBuilder.RenameTable(
                name: "PAYMENT_TRANSACTIONS",
                newName: "PaymentTransactions");

            migrationBuilder.RenameTable(
                name: "OVERRIDE_COST_ADJUSTMENTS",
                newName: "OverrideCostAdjustments");

            migrationBuilder.RenameTable(
                name: "OPERATIONAL_ALERTS",
                newName: "OperationalAlerts");

            migrationBuilder.RenameTable(
                name: "ONBOARDING_QUESTIONS",
                newName: "OnboardingQuestions");

            migrationBuilder.RenameTable(
                name: "ONBOARDING_ANSWER_OPTIONS",
                newName: "OnboardingAnswerOptions");

            migrationBuilder.RenameTable(
                name: "ONBOARDING_ANSWER_OPTION_CONDITIONS",
                newName: "OnboardingAnswerOptionConditions");

            migrationBuilder.RenameTable(
                name: "LEAD_COMMUNICATION_LOGS",
                newName: "LeadCommunicationLogs");

            migrationBuilder.RenameTable(
                name: "LEAD_ACTIVITIES",
                newName: "LeadActivities");

            migrationBuilder.RenameTable(
                name: "INVOICE_LINE_ITEMS",
                newName: "InvoiceLineItems");

            migrationBuilder.RenameTable(
                name: "GATEWAY_PRICE_MAPPINGS",
                newName: "GatewayPriceMappings");

            migrationBuilder.RenameTable(
                name: "EDITION_VERSIONS",
                newName: "EditionVersions");

            migrationBuilder.RenameTable(
                name: "EDITION_PROMOTIONS",
                newName: "EditionPromotions");

            migrationBuilder.RenameTable(
                name: "EDITION_PRICES",
                newName: "EditionPrices");

            migrationBuilder.RenameTable(
                name: "EDITION_FEATURES",
                newName: "EditionFeatures");

            migrationBuilder.RenameTable(
                name: "EDITION_CATEGORIES",
                newName: "EditionCategories");

            migrationBuilder.RenameTable(
                name: "DUNNING_NOTIFICATIONS",
                newName: "DUNNINGNOTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "CONNECT_PLATFORM_SETTINGS",
                newName: "ConnectPlatformSettings");

            migrationBuilder.RenameTable(
                name: "COMMISSION_LEDGER_ENTRIES",
                newName: "CommissionLedgerEntries");

            migrationBuilder.RenameTable(
                name: "COMMISSION_INVOICES",
                newName: "CommissionInvoices");

            migrationBuilder.RenameTable(
                name: "COMMISSION_CHARGE_ATTEMPTS",
                newName: "CommissionChargeAttempts");

            migrationBuilder.RenameTable(
                name: "ANALYTICS_SNAPSHOTS",
                newName: "AnalyticsSnapshots");

            migrationBuilder.RenameTable(
                name: "ANALYTICS_REPORT_PREFERENCES",
                newName: "AnalyticsReportPreferences");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Invoices",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "TAX_AMOUNT",
                table: "Invoices",
                newName: "TAXAMOUNT");

            migrationBuilder.RenameColumn(
                name: "SUB_TOTAL",
                table: "Invoices",
                newName: "SUBTOTAL");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "Invoices",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PAYMENT_INTENT_ID",
                table: "Invoices",
                newName: "STRIPEPAYMENTINTENTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_INVOICE_ID",
                table: "Invoices",
                newName: "STRIPEINVOICEID");

            migrationBuilder.RenameColumn(
                name: "SEQUENCE_NUMBER",
                table: "Invoices",
                newName: "SEQUENCENUMBER");

            migrationBuilder.RenameColumn(
                name: "PDF_URL",
                table: "Invoices",
                newName: "PDFURL");

            migrationBuilder.RenameColumn(
                name: "PAID_AT",
                table: "Invoices",
                newName: "PAIDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Invoices",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Invoices",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Invoices",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Invoices",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICE_NUMBER",
                table: "Invoices",
                newName: "INVOICENUMBER");

            migrationBuilder.RenameColumn(
                name: "DUE_DATE",
                table: "Invoices",
                newName: "DUEDATE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_AMOUNT",
                table: "Invoices",
                newName: "DISCOUNTAMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Invoices",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Invoices",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Invoices",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Invoices",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BILLING_CYCLE",
                table: "Invoices",
                newName: "BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_STATUS",
                table: "Invoices",
                newName: "IX_Invoices_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_TENANT_ID",
                table: "Invoices",
                newName: "IX_Invoices_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_SUBSCRIPTION_ID",
                table: "Invoices",
                newName: "IX_Invoices_SUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_STRIPE_INVOICE_ID",
                table: "Invoices",
                newName: "IX_Invoices_STRIPEINVOICEID");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_IS_DELETED",
                table: "Invoices",
                newName: "IX_Invoices_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICES_INVOICE_NUMBER",
                table: "Invoices",
                newName: "IX_Invoices_INVOICENUMBER");

            migrationBuilder.RenameColumn(
                name: "VALUE_TYPE",
                table: "Features",
                newName: "VALUETYPE");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "Features",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Features",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Features",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_VISIBLE_IN_U_I",
                table: "Features",
                newName: "ISVISIBLEINUI");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "Features",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_MARKETING_ONLY",
                table: "Features",
                newName: "ISMARKETINGONLY");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Features",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Features",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_EN",
                table: "Features",
                newName: "DISPLAYNAMEEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_AR",
                table: "Features",
                newName: "DISPLAYNAMEAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Features",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Features",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_VALUE",
                table: "Features",
                newName: "DEFAULTVALUE");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Features",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Features",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_FEATURES_NAME",
                table: "Features",
                newName: "IX_Features_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_FEATURES_MODULE",
                table: "Features",
                newName: "IX_Features_MODULE");

            migrationBuilder.RenameIndex(
                name: "IX_FEATURES_CATEGORY",
                table: "Features",
                newName: "IX_Features_CATEGORY");

            migrationBuilder.RenameIndex(
                name: "IX_FEATURES_IS_DELETED",
                table: "Features",
                newName: "IX_Features_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TRIAL_IS_FREE",
                table: "Editions",
                newName: "TRIALISFREE");

            migrationBuilder.RenameColumn(
                name: "TRIAL_DURATION_DAYS",
                table: "Editions",
                newName: "TRIALDURATIONDAYS");

            migrationBuilder.RenameColumn(
                name: "TRIAL_DISCOUNT_PERCENT",
                table: "Editions",
                newName: "TRIALDISCOUNTPERCENT");

            migrationBuilder.RenameColumn(
                name: "TIER_LEVEL",
                table: "Editions",
                newName: "TIERLEVEL");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PRODUCT_ID",
                table: "Editions",
                newName: "STRIPEPRODUCTID");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDATION_LABELS",
                table: "Editions",
                newName: "RECOMMENDATIONLABELS");

            migrationBuilder.RenameColumn(
                name: "OVERFLOW_POLICY",
                table: "Editions",
                newName: "OVERFLOWPOLICY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Editions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Editions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_ACTIVE_SUBSCRIPTIONS",
                table: "Editions",
                newName: "MAXACTIVESUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "Editions",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_SELF_SERVICE_ENABLED",
                table: "Editions",
                newName: "ISSELFSERVICEENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_RETIRED",
                table: "Editions",
                newName: "ISRETIRED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Editions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_CONTACT_SALES_ONLY",
                table: "Editions",
                newName: "ISCONTACTSALESONLY");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Editions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRACE_PERIOD_DAYS",
                table: "Editions",
                newName: "GRACEPERIODDAYS");

            migrationBuilder.RenameColumn(
                name: "FALLBACK_EDITION_ID",
                table: "Editions",
                newName: "FALLBACKEDITIONID");

            migrationBuilder.RenameColumn(
                name: "EDITION_CATEGORY_ID",
                table: "Editions",
                newName: "EDITIONCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_EN",
                table: "Editions",
                newName: "DISPLAYNAMEEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_AR",
                table: "Editions",
                newName: "DISPLAYNAMEAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Editions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Editions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CURRENT_VERSION",
                table: "Editions",
                newName: "CURRENTVERSION");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY_TENANT_ID",
                table: "Editions",
                newName: "CREATEDBYTENANTID");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Editions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Editions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONNECT_COMMISSION_RATE",
                table: "Editions",
                newName: "CONNECTCOMMISSIONRATE");

            migrationBuilder.RenameColumn(
                name: "ALLOW_YEARLY",
                table: "Editions",
                newName: "ALLOWYEARLY");

            migrationBuilder.RenameColumn(
                name: "ALLOW_TRIAL",
                table: "Editions",
                newName: "ALLOWTRIAL");

            migrationBuilder.RenameColumn(
                name: "ALLOW_MONTHLY",
                table: "Editions",
                newName: "ALLOWMONTHLY");

            migrationBuilder.RenameColumn(
                name: "ALLOW_LIFETIME",
                table: "Editions",
                newName: "ALLOWLIFETIME");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_NAME",
                table: "Editions",
                newName: "IX_Editions_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_IS_RETIRED",
                table: "Editions",
                newName: "IX_Editions_ISRETIRED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_IS_DELETED",
                table: "Editions",
                newName: "IX_Editions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_FALLBACK_EDITION_ID",
                table: "Editions",
                newName: "IX_Editions_FALLBACKEDITIONID");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_EDITION_CATEGORY_ID",
                table: "Editions",
                newName: "IX_Editions_EDITIONCATEGORYID");

            migrationBuilder.RenameIndex(
                name: "IX_EDITIONS_CREATED_BY_TENANT_ID",
                table: "Editions",
                newName: "IX_Editions_CREATEDBYTENANTID");

            migrationBuilder.RenameColumn(
                name: "USER_ID",
                table: "UserSubscriptions",
                newName: "USERID");

            migrationBuilder.RenameColumn(
                name: "TRIAL_ENDS_AT",
                table: "UserSubscriptions",
                newName: "TRIALENDSAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_VERSION_NUMBER",
                table: "UserSubscriptions",
                newName: "TENANTPLANVERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_ID",
                table: "UserSubscriptions",
                newName: "TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "UserSubscriptions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUSPENDED_AT",
                table: "UserSubscriptions",
                newName: "SUSPENDEDAT");

            migrationBuilder.RenameColumn(
                name: "STARTED_AT",
                table: "UserSubscriptions",
                newName: "STARTEDAT");

            migrationBuilder.RenameColumn(
                name: "PROMOTION_ID",
                table: "UserSubscriptions",
                newName: "PROMOTIONID");

            migrationBuilder.RenameColumn(
                name: "PROMOTION_CODE",
                table: "UserSubscriptions",
                newName: "PROMOTIONCODE");

            migrationBuilder.RenameColumn(
                name: "PAYMENT_METHOD",
                table: "UserSubscriptions",
                newName: "PAYMENTMETHOD");

            migrationBuilder.RenameColumn(
                name: "ORIGINAL_PRICE",
                table: "UserSubscriptions",
                newName: "ORIGINALPRICE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "UserSubscriptions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "UserSubscriptions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SELF_SERVICE",
                table: "UserSubscriptions",
                newName: "ISSELFSERVICE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "UserSubscriptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_AUTO_RENEW",
                table: "UserSubscriptions",
                newName: "ISAUTORENEW");

            migrationBuilder.RenameColumn(
                name: "GRACE_PERIOD_ENDS_AT",
                table: "UserSubscriptions",
                newName: "GRACEPERIODENDSAT");

            migrationBuilder.RenameColumn(
                name: "EXTERNAL_REF",
                table: "UserSubscriptions",
                newName: "EXTERNALREF");

            migrationBuilder.RenameColumn(
                name: "EXTERNAL_PAYMENT_ID",
                table: "UserSubscriptions",
                newName: "EXTERNALPAYMENTID");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "UserSubscriptions",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_AMOUNT",
                table: "UserSubscriptions",
                newName: "DISCOUNTAMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "UserSubscriptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "UserSubscriptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "UserSubscriptions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "UserSubscriptions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CANCELLED_AT",
                table: "UserSubscriptions",
                newName: "CANCELLEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_USER_ID_TENANT_ID_STATUS",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_USERID_TENANTID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_USER_ID",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_USERID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_TRIAL_ENDS_AT",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_TRIALENDSAT");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_TENANT_PLAN_ID",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_TENANTPLANID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_TENANT_ID",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_STATUS",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_PROMOTION_ID",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_PROMOTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_IS_DELETED",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_USER_SUBSCRIPTIONS_EXPIRES_AT",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "USER_GROUP_COUNT",
                table: "TRIALSNAPSHOTS",
                newName: "USERGROUPCOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TRIALSNAPSHOTS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUB_TENANT_COUNT",
                table: "TRIALSNAPSHOTS",
                newName: "SUBTENANTCOUNT");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "TRIALSNAPSHOTS",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "ROLE_COUNT",
                table: "TRIALSNAPSHOTS",
                newName: "ROLECOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TRIALSNAPSHOTS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TRIALSNAPSHOTS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TRIALSNAPSHOTS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TRIALSNAPSHOTS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TRIALSNAPSHOTS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TRIALSNAPSHOTS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TRIALSNAPSHOTS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TRIALSNAPSHOTS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CAPTURED_AT",
                table: "TRIALSNAPSHOTS",
                newName: "CAPTUREDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_COUNT",
                table: "TRIALSNAPSHOTS",
                newName: "ADMINCOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_TRIAL_SNAPSHOTS_SUBSCRIPTION_ID",
                table: "TRIALSNAPSHOTS",
                newName: "IX_TRIALSNAPSHOTS_SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TrialNotifications",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "TrialNotifications",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "SENT_TO_EMAIL",
                table: "TrialNotifications",
                newName: "SENTTOEMAIL");

            migrationBuilder.RenameColumn(
                name: "SENT_AT",
                table: "TrialNotifications",
                newName: "SENTAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TrialNotifications",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TrialNotifications",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TrialNotifications",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TrialNotifications",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TrialNotifications",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TrialNotifications",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TrialNotifications",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TrialNotifications",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TRIAL_NOTIFICATIONS_TENANT_ID",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TRIAL_NOTIFICATIONS_SUBSCRIPTION_ID_STAGE",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_SUBSCRIPTIONID_STAGE");

            migrationBuilder.RenameIndex(
                name: "IX_TRIAL_NOTIFICATIONS_IS_DELETED",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TRIAL_ENDS_AT",
                table: "TenantSubscriptions",
                newName: "TRIALENDSAT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_AMOUNT_USD",
                table: "TenantSubscriptions",
                newName: "TOTALAMOUNTUSD");

            migrationBuilder.RenameColumn(
                name: "TOTAL_AMOUNT",
                table: "TenantSubscriptions",
                newName: "TOTALAMOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantSubscriptions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUSPENSION_REASON",
                table: "TenantSubscriptions",
                newName: "SUSPENSIONREASON");

            migrationBuilder.RenameColumn(
                name: "START_DATE",
                table: "TenantSubscriptions",
                newName: "STARTDATE");

            migrationBuilder.RenameColumn(
                name: "REFUND_TYPE",
                table: "TenantSubscriptions",
                newName: "REFUNDTYPE");

            migrationBuilder.RenameColumn(
                name: "REFUND_REASON",
                table: "TenantSubscriptions",
                newName: "REFUNDREASON");

            migrationBuilder.RenameColumn(
                name: "REFUND_AMOUNT",
                table: "TenantSubscriptions",
                newName: "REFUNDAMOUNT");

            migrationBuilder.RenameColumn(
                name: "REFUNDED_AT",
                table: "TenantSubscriptions",
                newName: "REFUNDEDAT");

            migrationBuilder.RenameColumn(
                name: "PROMOTION_EXPIRES_AT",
                table: "TenantSubscriptions",
                newName: "PROMOTIONEXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "PROMOTION_DISCOUNT",
                table: "TenantSubscriptions",
                newName: "PROMOTIONDISCOUNT");

            migrationBuilder.RenameColumn(
                name: "PAYMENT_GATEWAY",
                table: "TenantSubscriptions",
                newName: "PAYMENTGATEWAY");

            migrationBuilder.RenameColumn(
                name: "NEGOTIATED_AMOUNT",
                table: "TenantSubscriptions",
                newName: "NEGOTIATEDAMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantSubscriptions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantSubscriptions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantSubscriptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_CUSTOM_PRICE",
                table: "TenantSubscriptions",
                newName: "ISCUSTOMPRICE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantSubscriptions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRACE_PERIOD_ENDS_AT",
                table: "TenantSubscriptions",
                newName: "GRACEPERIODENDSAT");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_SUBSCRIPTION_ID",
                table: "TenantSubscriptions",
                newName: "GATEWAYSUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_CUSTOMER_ID",
                table: "TenantSubscriptions",
                newName: "GATEWAYCUSTOMERID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_CHECKOUT_SESSION_ID",
                table: "TenantSubscriptions",
                newName: "GATEWAYCHECKOUTSESSIONID");

            migrationBuilder.RenameColumn(
                name: "EXPIRY_BEHAVIOR",
                table: "TenantSubscriptions",
                newName: "EXPIRYBEHAVIOR");

            migrationBuilder.RenameColumn(
                name: "EXCHANGE_RATE_TO_USD",
                table: "TenantSubscriptions",
                newName: "EXCHANGERATETOUSD");

            migrationBuilder.RenameColumn(
                name: "END_DATE",
                table: "TenantSubscriptions",
                newName: "ENDDATE");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "TenantSubscriptions",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADED_FROM_TYPE",
                table: "TenantSubscriptions",
                newName: "DOWNGRADEDFROMTYPE");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADED_FROM_END_DATE",
                table: "TenantSubscriptions",
                newName: "DOWNGRADEDFROMENDDATE");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADED_FROM_EDITION_ID",
                table: "TenantSubscriptions",
                newName: "DOWNGRADEDFROMEDITIONID");

            migrationBuilder.RenameColumn(
                name: "DOWNGRADED_AT",
                table: "TenantSubscriptions",
                newName: "DOWNGRADEDAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantSubscriptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantSubscriptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantSubscriptions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantSubscriptions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCY_STAMP",
                table: "TenantSubscriptions",
                newName: "CONCURRENCYSTAMP");

            migrationBuilder.RenameColumn(
                name: "BASE_AMOUNT",
                table: "TenantSubscriptions",
                newName: "BASEAMOUNT");

            migrationBuilder.RenameColumn(
                name: "APPLIED_PROMO_CODE",
                table: "TenantSubscriptions",
                newName: "APPLIEDPROMOCODE");

            migrationBuilder.RenameColumn(
                name: "APPLIED_PROMOTION_NAME",
                table: "TenantSubscriptions",
                newName: "APPLIEDPROMOTIONNAME");

            migrationBuilder.RenameColumn(
                name: "APPLIED_PROMOTION_ID",
                table: "TenantSubscriptions",
                newName: "APPLIEDPROMOTIONID");

            migrationBuilder.RenameColumn(
                name: "ADJUSTMENT_AMOUNT",
                table: "TenantSubscriptions",
                newName: "ADJUSTMENTAMOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TRIAL_ENDS_AT",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_TRIALENDSAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID_TYPE_STATUS",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_TENANTID_TYPE_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_TENANT_ID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_IS_DELETED",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_GRACE_PERIOD_ENDS_AT",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_GRACEPERIODENDSAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_GATEWAY_SUBSCRIPTION_ID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_GATEWAYSUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_EDITION_ID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_EDITIONID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_SUBSCRIPTIONS_DOWNGRADED_FROM_EDITION_ID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID");

            migrationBuilder.RenameColumn(
                name: "TOTAL_PAYOUTS_COUNT",
                table: "TenantStripeAccounts",
                newName: "TOTALPAYOUTSCOUNT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_PAYOUTS_AMOUNT",
                table: "TenantStripeAccounts",
                newName: "TOTALPAYOUTSAMOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantStripeAccounts",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_ACCOUNT_ID",
                table: "TenantStripeAccounts",
                newName: "STRIPEACCOUNTID");

            migrationBuilder.RenameColumn(
                name: "PAYOUT_DELAY_DAYS",
                table: "TenantStripeAccounts",
                newName: "PAYOUTDELAYDAYS");

            migrationBuilder.RenameColumn(
                name: "PAYOUTS_ENABLED",
                table: "TenantStripeAccounts",
                newName: "PAYOUTSENABLED");

            migrationBuilder.RenameColumn(
                name: "ONBOARDING_STATUS",
                table: "TenantStripeAccounts",
                newName: "ONBOARDINGSTATUS");

            migrationBuilder.RenameColumn(
                name: "ONBOARDING_COMPLETED_AT",
                table: "TenantStripeAccounts",
                newName: "ONBOARDINGCOMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantStripeAccounts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantStripeAccounts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_PAYOUT_AT",
                table: "TenantStripeAccounts",
                newName: "LASTPAYOUTAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantStripeAccounts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantStripeAccounts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISABLED_REASON",
                table: "TenantStripeAccounts",
                newName: "DISABLEDREASON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantStripeAccounts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantStripeAccounts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_CURRENCY",
                table: "TenantStripeAccounts",
                newName: "DEFAULTCURRENCY");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantStripeAccounts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantStripeAccounts",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_RATE",
                table: "TenantStripeAccounts",
                newName: "COMMISSIONRATE");

            migrationBuilder.RenameColumn(
                name: "CHARGES_ENABLED",
                table: "TenantStripeAccounts",
                newName: "CHARGESENABLED");

            migrationBuilder.RenameColumn(
                name: "ACCOUNT_TYPE",
                table: "TenantStripeAccounts",
                newName: "ACCOUNTTYPE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_TENANT_ID",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_STRIPE_ACCOUNT_ID",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_STRIPEACCOUNTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_ONBOARDING_STATUS",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_ONBOARDINGSTATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_STRIPE_ACCOUNTS_IS_DELETED",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TRIAL_IS_FREE",
                table: "TenantPlans",
                newName: "TRIALISFREE");

            migrationBuilder.RenameColumn(
                name: "TRIAL_DISCOUNT_PERCENT",
                table: "TenantPlans",
                newName: "TRIALDISCOUNTPERCENT");

            migrationBuilder.RenameColumn(
                name: "TRIAL_DAYS",
                table: "TenantPlans",
                newName: "TRIALDAYS");

            migrationBuilder.RenameColumn(
                name: "TIER_LEVEL",
                table: "TenantPlans",
                newName: "TIERLEVEL");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantPlans",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "TenantPlans",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantPlans",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantPlans",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_USERS",
                table: "TenantPlans",
                newName: "MAXUSERS");

            migrationBuilder.RenameColumn(
                name: "MAX_SUBSCRIBERS",
                table: "TenantPlans",
                newName: "MAXSUBSCRIBERS");

            migrationBuilder.RenameColumn(
                name: "IS_SELF_SERVICE_ENABLED",
                table: "TenantPlans",
                newName: "ISSELFSERVICEENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_RETIRED",
                table: "TenantPlans",
                newName: "ISRETIRED");

            migrationBuilder.RenameColumn(
                name: "IS_PUBLIC",
                table: "TenantPlans",
                newName: "ISPUBLIC");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPlans",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_CONTACT_SALES_ONLY",
                table: "TenantPlans",
                newName: "ISCONTACTSALESONLY");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPlans",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_NAME",
                table: "TenantPlans",
                newName: "ICONNAME");

            migrationBuilder.RenameColumn(
                name: "GRACE_PERIOD_DAYS",
                table: "TenantPlans",
                newName: "GRACEPERIODDAYS");

            migrationBuilder.RenameColumn(
                name: "FALLBACK_PLAN_ID",
                table: "TenantPlans",
                newName: "FALLBACKPLANID");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_EN",
                table: "TenantPlans",
                newName: "DISPLAYNAMEEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_AR",
                table: "TenantPlans",
                newName: "DISPLAYNAMEAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPlans",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPlans",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CURRENT_VERSION",
                table: "TenantPlans",
                newName: "CURRENTVERSION");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantPlans",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantPlans",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BADGE_TEXT",
                table: "TenantPlans",
                newName: "BADGETEXT");

            migrationBuilder.RenameColumn(
                name: "ALLOW_YEARLY",
                table: "TenantPlans",
                newName: "ALLOWYEARLY");

            migrationBuilder.RenameColumn(
                name: "ALLOW_TRIAL",
                table: "TenantPlans",
                newName: "ALLOWTRIAL");

            migrationBuilder.RenameColumn(
                name: "ALLOW_MONTHLY",
                table: "TenantPlans",
                newName: "ALLOWMONTHLY");

            migrationBuilder.RenameColumn(
                name: "ALLOW_LIFETIME",
                table: "TenantPlans",
                newName: "ALLOWLIFETIME");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_TENANT_ID_SORT_ORDER",
                table: "TenantPlans",
                newName: "IX_TenantPlans_TENANTID_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_TENANT_ID_NAME",
                table: "TenantPlans",
                newName: "IX_TenantPlans_TENANTID_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_TENANT_ID",
                table: "TenantPlans",
                newName: "IX_TenantPlans_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_STATUS",
                table: "TenantPlans",
                newName: "IX_TenantPlans_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_IS_PUBLIC",
                table: "TenantPlans",
                newName: "IX_TenantPlans_ISPUBLIC");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_IS_DELETED",
                table: "TenantPlans",
                newName: "IX_TenantPlans_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_IS_ACTIVE",
                table: "TenantPlans",
                newName: "IX_TenantPlans_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLANS_FALLBACK_PLAN_ID",
                table: "TenantPlans",
                newName: "IX_TenantPlans_FALLBACKPLANID");

            migrationBuilder.RenameColumn(
                name: "VERSION_NUMBER",
                table: "TenantPlanVersions",
                newName: "VERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_ID",
                table: "TenantPlanVersions",
                newName: "TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_BY",
                table: "TenantPlanVersions",
                newName: "PUBLISHEDBY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_AT",
                table: "TenantPlanVersions",
                newName: "PUBLISHEDAT");

            migrationBuilder.RenameColumn(
                name: "PRICING_SNAPSHOT_JSON",
                table: "TenantPlanVersions",
                newName: "PRICINGSNAPSHOTJSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantPlanVersions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantPlanVersions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPlanVersions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPlanVersions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATURE_VALUES_JSON",
                table: "TenantPlanVersions",
                newName: "FEATUREVALUESJSON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPlanVersions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPlanVersions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantPlanVersions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantPlanVersions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CHANGE_NOTES",
                table: "TenantPlanVersions",
                newName: "CHANGENOTES");

            migrationBuilder.RenameColumn(
                name: "ARCHIVED_AT",
                table: "TenantPlanVersions",
                newName: "ARCHIVEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID_VERSION_NUMBER",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_TENANTPLANID_VERSIONNUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_VERSIONS_TENANT_PLAN_ID",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_TENANTPLANID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_VERSIONS_STATUS",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_VERSIONS_IS_DELETED",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_ID",
                table: "TenantPlanPromotions",
                newName: "TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantPlanPromotions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STARTS_AT",
                table: "TenantPlanPromotions",
                newName: "STARTSAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantPlanPromotions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantPlanPromotions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MINIMUM_AMOUNT",
                table: "TenantPlanPromotions",
                newName: "MINIMUMAMOUNT");

            migrationBuilder.RenameColumn(
                name: "MAX_REDEMPTIONS",
                table: "TenantPlanPromotions",
                newName: "MAXREDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "IS_STACKABLE",
                table: "TenantPlanPromotions",
                newName: "ISSTACKABLE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPlanPromotions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_AUTO_APPLIED",
                table: "TenantPlanPromotions",
                newName: "ISAUTOAPPLIED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPlanPromotions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "TenantPlanPromotions",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_VALUE",
                table: "TenantPlanPromotions",
                newName: "DISCOUNTVALUE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_TYPE",
                table: "TenantPlanPromotions",
                newName: "DISCOUNTTYPE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPlanPromotions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPlanPromotions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CURRENT_REDEMPTIONS",
                table: "TenantPlanPromotions",
                newName: "CURRENTREDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantPlanPromotions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantPlanPromotions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APPLICABLE_CYCLES",
                table: "TenantPlanPromotions",
                newName: "APPLICABLECYCLES");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_PLAN_ID",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_TENANTPLANID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID_CODE",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_TENANTID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_TENANT_ID",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PROMOTIONS_IS_DELETED",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_ID",
                table: "TenantPlanPrices",
                newName: "TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantPlanPrices",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantPlanPrices",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPlanPrices",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPlanPrices",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPlanPrices",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPlanPrices",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantPlanPrices",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantPlanPrices",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BILLING_CYCLE",
                table: "TenantPlanPrices",
                newName: "BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID_CURRENCY_BILLING_CYCLE",
                table: "TenantPlanPrices",
                newName: "IX_TenantPlanPrices_TENANTPLANID_CURRENCY_BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_PRICES_TENANT_PLAN_ID",
                table: "TenantPlanPrices",
                newName: "IX_TenantPlanPrices_TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "TENANT_PLAN_ID",
                table: "TenantPlanFeatures",
                newName: "TENANTPLANID");

            migrationBuilder.RenameColumn(
                name: "TENANT_FEATURE_DEFINITION_ID",
                table: "TenantPlanFeatures",
                newName: "TENANTFEATUREDEFINITIONID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPlanFeatures",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPlanFeatures",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPlanFeatures",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPlanFeatures",
                newName: "DELETEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID_TENANT_FEATURE_DEFINITION_ID",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_TENANTPLANID_TENANTFEATUREDEFINITIONID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_PLAN_ID",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_TENANTPLANID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PLAN_FEATURES_TENANT_FEATURE_DEFINITION_ID",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_TENANTFEATUREDEFINITIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantPaymentGateways",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantPaymentGateways",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantPaymentGateways",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MERCHANT_ID",
                table: "TenantPaymentGateways",
                newName: "MERCHANTID");

            migrationBuilder.RenameColumn(
                name: "LAST_VERIFIED_AT",
                table: "TenantPaymentGateways",
                newName: "LASTVERIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_VERIFIED",
                table: "TenantPaymentGateways",
                newName: "ISVERIFIED");

            migrationBuilder.RenameColumn(
                name: "IS_TEST_MODE",
                table: "TenantPaymentGateways",
                newName: "ISTESTMODE");

            migrationBuilder.RenameColumn(
                name: "IS_ENABLED",
                table: "TenantPaymentGateways",
                newName: "ISENABLED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantPaymentGateways",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_DEFAULT",
                table: "TenantPaymentGateways",
                newName: "ISDEFAULT");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantPaymentGateways",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTED_WEBHOOK_SECRET",
                table: "TenantPaymentGateways",
                newName: "ENCRYPTEDWEBHOOKSECRET");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTED_SECRET_KEY",
                table: "TenantPaymentGateways",
                newName: "ENCRYPTEDSECRETKEY");

            migrationBuilder.RenameColumn(
                name: "ENCRYPTED_API_KEY",
                table: "TenantPaymentGateways",
                newName: "ENCRYPTEDAPIKEY");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_LABEL",
                table: "TenantPaymentGateways",
                newName: "DISPLAYLABEL");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantPaymentGateways",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantPaymentGateways",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantPaymentGateways",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantPaymentGateways",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_PAYMENT_GATEWAYS_TENANT_ID_GATEWAY",
                table: "TenantPaymentGateways",
                newName: "IX_TenantPaymentGateways_TENANTID_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantFeatureOverrides",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantFeatureOverrides",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantFeatureOverrides",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantFeatureOverrides",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantFeatureOverrides",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATURE_ID",
                table: "TenantFeatureOverrides",
                newName: "FEATUREID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantFeatureOverrides",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantFeatureOverrides",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantFeatureOverrides",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantFeatureOverrides",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID_FEATURE_ID",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_TENANTID_FEATUREID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_TENANT_ID",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_IS_DELETED",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_OVERRIDES_FEATURE_ID",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_FEATUREID");

            migrationBuilder.RenameColumn(
                name: "VALUE_TYPE",
                table: "TenantFeatureDefinitions",
                newName: "VALUETYPE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "TenantFeatureDefinitions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "TenantFeatureDefinitions",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "TenantFeatureDefinitions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "TenantFeatureDefinitions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "TenantFeatureDefinitions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "TenantFeatureDefinitions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_EN",
                table: "TenantFeatureDefinitions",
                newName: "DISPLAYNAMEEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_AR",
                table: "TenantFeatureDefinitions",
                newName: "DISPLAYNAMEAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "TenantFeatureDefinitions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "TenantFeatureDefinitions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_VALUE",
                table: "TenantFeatureDefinitions",
                newName: "DEFAULTVALUE");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "TenantFeatureDefinitions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "TenantFeatureDefinitions",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID_KEY",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_TENANTID_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_TENANT_ID",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TENANT_FEATURE_DEFINITIONS_IS_DELETED",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "STRIPE_EVENT_ID",
                table: "StripeEventLogs",
                newName: "STRIPEEVENTID");

            migrationBuilder.RenameColumn(
                name: "SAFE_METADATA_JSON",
                table: "StripeEventLogs",
                newName: "SAFEMETADATAJSON");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_AT",
                table: "StripeEventLogs",
                newName: "PROCESSEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "StripeEventLogs",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "StripeEventLogs",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "StripeEventLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "StripeEventLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENT_TYPE",
                table: "StripeEventLogs",
                newName: "EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "StripeEventLogs",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "StripeEventLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "StripeEventLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "StripeEventLogs",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "StripeEventLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPT_COUNT",
                table: "StripeEventLogs",
                newName: "ATTEMPTCOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_STRIPE_EVENT_LOGS_STRIPE_EVENT_ID",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_STRIPEEVENTID");

            migrationBuilder.RenameIndex(
                name: "IX_STRIPE_EVENT_LOGS_STATUS_PROCESSED_AT",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_STATUS_PROCESSEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_STRIPE_EVENT_LOGS_IS_DELETED",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TRUSTED_BY_LABEL_EN",
                table: "SignupWelcomeContents",
                newName: "TRUSTEDBYLABELEN");

            migrationBuilder.RenameColumn(
                name: "TRUSTED_BY_LABEL_AR",
                table: "SignupWelcomeContents",
                newName: "TRUSTEDBYLABELAR");

            migrationBuilder.RenameColumn(
                name: "TRUSTED_BY_COUNT",
                table: "SignupWelcomeContents",
                newName: "TRUSTEDBYCOUNT");

            migrationBuilder.RenameColumn(
                name: "SUBCOPY_EN",
                table: "SignupWelcomeContents",
                newName: "SUBCOPYEN");

            migrationBuilder.RenameColumn(
                name: "SUBCOPY_AR",
                table: "SignupWelcomeContents",
                newName: "SUBCOPYAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SignupWelcomeContents",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SignupWelcomeContents",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "SignupWelcomeContents",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SignupWelcomeContents",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SignupWelcomeContents",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HEADLINE_EN",
                table: "SignupWelcomeContents",
                newName: "HEADLINEEN");

            migrationBuilder.RenameColumn(
                name: "HEADLINE_AR",
                table: "SignupWelcomeContents",
                newName: "HEADLINEAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SignupWelcomeContents",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SignupWelcomeContents",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CTA_LABEL_EN",
                table: "SignupWelcomeContents",
                newName: "CTALABELEN");

            migrationBuilder.RenameColumn(
                name: "CTA_LABEL_AR",
                table: "SignupWelcomeContents",
                newName: "CTALABELAR");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SignupWelcomeContents",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SignupWelcomeContents",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_WELCOME_CONTENTS_KEY",
                table: "SignupWelcomeContents",
                newName: "IX_SignupWelcomeContents_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_WELCOME_CONTENTS_IS_DELETED",
                table: "SignupWelcomeContents",
                newName: "IX_SignupWelcomeContents_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "SignupTrustMarks",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SignupTrustMarks",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SignupTrustMarks",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LABEL_EN",
                table: "SignupTrustMarks",
                newName: "LABELEN");

            migrationBuilder.RenameColumn(
                name: "LABEL_AR",
                table: "SignupTrustMarks",
                newName: "LABELAR");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "SignupTrustMarks",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_REAL_DATA",
                table: "SignupTrustMarks",
                newName: "ISREALDATA");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SignupTrustMarks",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SignupTrustMarks",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_KEY",
                table: "SignupTrustMarks",
                newName: "ICONKEY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SignupTrustMarks",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SignupTrustMarks",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SignupTrustMarks",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SignupTrustMarks",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSET_URL",
                table: "SignupTrustMarks",
                newName: "ASSETURL");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_TRUST_MARKS_SORT_ORDER",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_TRUST_MARKS_KEY",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_TRUST_MARKS_IS_DELETED",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "VALUE_JSON",
                table: "SignupSessionAnswers",
                newName: "VALUEJSON");

            migrationBuilder.RenameColumn(
                name: "SIGNUP_SESSION_REF",
                table: "SignupSessionAnswers",
                newName: "SIGNUPSESSIONREF");

            migrationBuilder.RenameColumn(
                name: "QUESTION_KEY",
                table: "SignupSessionAnswers",
                newName: "QUESTIONKEY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SignupSessionAnswers",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SignupSessionAnswers",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SignupSessionAnswers",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SignupSessionAnswers",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SignupSessionAnswers",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SignupSessionAnswers",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SignupSessionAnswers",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SignupSessionAnswers",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ANSWERED_AT",
                table: "SignupSessionAnswers",
                newName: "ANSWEREDAT");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF_QUESTION_KEY",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_SIGNUPSESSIONREF_QUESTIONKEY");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_SIGNUP_SESSION_REF",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_SIGNUPSESSIONREF");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_SESSION_ANSWERS_IS_DELETED",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "SignupCustomerLogos",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SignupCustomerLogos",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SignupCustomerLogos",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "SignupCustomerLogos",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_REAL_DATA",
                table: "SignupCustomerLogos",
                newName: "ISREALDATA");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SignupCustomerLogos",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SignupCustomerLogos",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SignupCustomerLogos",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SignupCustomerLogos",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SignupCustomerLogos",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SignupCustomerLogos",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSET_URL",
                table: "SignupCustomerLogos",
                newName: "ASSETURL");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_SORT_ORDER",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_KEY",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_CUSTOMER_LOGOS_IS_DELETED",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SignupContentSettings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SignupContentSettings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SignupContentSettings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SignupContentSettings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SignupContentSettings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SignupContentSettings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SignupContentSettings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SignupContentSettings",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONTENT_MODE",
                table: "SignupContentSettings",
                newName: "CONTENTMODE");

            migrationBuilder.RenameIndex(
                name: "IX_SIGNUP_CONTENT_SETTINGS_KEY",
                table: "SignupContentSettings",
                newName: "IX_SignupContentSettings_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "RecurringBillingAttempts",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "RecurringBillingAttempts",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_TYPE",
                table: "RecurringBillingAttempts",
                newName: "SUBJECTTYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "RecurringBillingAttempts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "RecurringBillingAttempts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_RECONCILED_AT",
                table: "RecurringBillingAttempts",
                newName: "LASTRECONCILEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "RecurringBillingAttempts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "RecurringBillingAttempts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCY_KEY",
                table: "RecurringBillingAttempts",
                newName: "IDEMPOTENCYKEY");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_TRANSACTION_ID",
                table: "RecurringBillingAttempts",
                newName: "GATEWAYTRANSACTIONID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_ORDER_ID",
                table: "RecurringBillingAttempts",
                newName: "GATEWAYORDERID");

            migrationBuilder.RenameColumn(
                name: "FAILURE_REASON",
                table: "RecurringBillingAttempts",
                newName: "FAILUREREASON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "RecurringBillingAttempts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "RecurringBillingAttempts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "RecurringBillingAttempts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "RecurringBillingAttempts",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCY_STAMP",
                table: "RecurringBillingAttempts",
                newName: "CONCURRENCYSTAMP");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "RecurringBillingAttempts",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "CHARGE_STARTED_AT",
                table: "RecurringBillingAttempts",
                newName: "CHARGESTARTEDAT");

            migrationBuilder.RenameColumn(
                name: "BILLING_PERIOD_END_UTC",
                table: "RecurringBillingAttempts",
                newName: "BILLINGPERIODENDUTC");

            migrationBuilder.RenameColumn(
                name: "ATTEMPT_COUNT",
                table: "RecurringBillingAttempts",
                newName: "ATTEMPTCOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_TENANT_ID",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_SUBSCRIPTION_ID_BILLING_PERIOD_END_UTC",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_SUBSCRIPTIONID_BILLINGPERIODENDUTC");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_IS_DELETED",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_IDEMPOTENCY_KEY",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_IDEMPOTENCYKEY");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_TRANSACTION_ID",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_GATEWAYTRANSACTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_STATUS_CHARGE_STARTED_AT",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_GATEWAY_STATUS_CHARGESTARTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_RECURRING_BILLING_ATTEMPTS_GATEWAY_ORDER_ID",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_GATEWAYORDERID");

            migrationBuilder.RenameColumn(
                name: "SCORE_BONUS",
                table: "RecommendationRules",
                newName: "SCOREBONUS");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDED_TIER_LEVEL",
                table: "RecommendationRules",
                newName: "RECOMMENDEDTIERLEVEL");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDED_EDITION_ID",
                table: "RecommendationRules",
                newName: "RECOMMENDEDEDITIONID");

            migrationBuilder.RenameColumn(
                name: "REASON_EN",
                table: "RecommendationRules",
                newName: "REASONEN");

            migrationBuilder.RenameColumn(
                name: "REASON_AR",
                table: "RecommendationRules",
                newName: "REASONAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "RecommendationRules",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "RecommendationRules",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "RecommendationRules",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "RecommendationRules",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "RecommendationRules",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITION_CATEGORY_ID",
                table: "RecommendationRules",
                newName: "EDITIONCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "RecommendationRules",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "RecommendationRules",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "RecommendationRules",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "RecommendationRules",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONDITION_JSON",
                table: "RecommendationRules",
                newName: "CONDITIONJSON");

            migrationBuilder.RenameIndex(
                name: "IX_RECOMMENDATION_RULES_RECOMMENDED_EDITION_ID",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_RECOMMENDEDEDITIONID");

            migrationBuilder.RenameIndex(
                name: "IX_RECOMMENDATION_RULES_PRIORITY",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_PRIORITY");

            migrationBuilder.RenameIndex(
                name: "IX_RECOMMENDATION_RULES_IS_DELETED",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_RECOMMENDATION_RULES_EDITION_CATEGORY_ID",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_EDITIONCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "QuotaCounters",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_TYPE",
                table: "QuotaCounters",
                newName: "RESOURCETYPE");

            migrationBuilder.RenameColumn(
                name: "POOL_ROOT_TENANT_ID",
                table: "QuotaCounters",
                newName: "POOLROOTTENANTID");

            migrationBuilder.RenameColumn(
                name: "POOL_MAX",
                table: "QuotaCounters",
                newName: "POOLMAX");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "QuotaCounters",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "QuotaCounters",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "QuotaCounters",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "QuotaCounters",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "QuotaCounters",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "QuotaCounters",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "QuotaCounters",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "QuotaCounters",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_QUOTA_COUNTERS_TENANT_ID_RESOURCE_TYPE",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_TENANTID_RESOURCETYPE");

            migrationBuilder.RenameIndex(
                name: "IX_QUOTA_COUNTERS_TENANT_ID",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID_RESOURCE_TYPE_IS_DELETED",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_POOLROOTTENANTID_RESOURCETYPE_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_QUOTA_COUNTERS_POOL_ROOT_TENANT_ID",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_POOLROOTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_QUOTA_COUNTERS_IS_DELETED",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PromotionRedemptions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REDEEMED_AT",
                table: "PromotionRedemptions",
                newName: "REDEEMEDAT");

            migrationBuilder.RenameColumn(
                name: "PROMOTION_ID",
                table: "PromotionRedemptions",
                newName: "PROMOTIONID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PromotionRedemptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PromotionRedemptions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EMAIL_HASH",
                table: "PromotionRedemptions",
                newName: "EMAILHASH");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PromotionRedemptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PromotionRedemptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PROMOTION_REDEMPTIONS_TENANT_ID",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PROMOTION_REDEMPTIONS_REDEEMED_AT",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_REDEEMEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID_EMAIL_HASH",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_PROMOTIONID_EMAILHASH");

            migrationBuilder.RenameIndex(
                name: "IX_PROMOTION_REDEMPTIONS_PROMOTION_ID",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_PROMOTIONID");

            migrationBuilder.RenameColumn(
                name: "TEAM_SIZE",
                table: "PlatformLeads",
                newName: "TEAMSIZE");

            migrationBuilder.RenameColumn(
                name: "REQUESTED_AT",
                table: "PlatformLeads",
                newName: "REQUESTEDAT");

            migrationBuilder.RenameColumn(
                name: "PRIMARY_PRIORITY",
                table: "PlatformLeads",
                newName: "PRIMARYPRIORITY");

            migrationBuilder.RenameColumn(
                name: "PARENT_LEAD_ID",
                table: "PlatformLeads",
                newName: "PARENTLEADID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PlatformLeads",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PlatformLeads",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PlatformLeads",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PlatformLeads",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITION_KEY",
                table: "PlatformLeads",
                newName: "EDITIONKEY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PlatformLeads",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PlatformLeads",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PlatformLeads",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PlatformLeads",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONVERTED_TO_TENANT_ID",
                table: "PlatformLeads",
                newName: "CONVERTEDTOTENANTID");

            migrationBuilder.RenameColumn(
                name: "CONVERTED_AT",
                table: "PlatformLeads",
                newName: "CONVERTEDAT");

            migrationBuilder.RenameColumn(
                name: "CONTACT_NAME",
                table: "PlatformLeads",
                newName: "CONTACTNAME");

            migrationBuilder.RenameColumn(
                name: "COMPANY_NAME",
                table: "PlatformLeads",
                newName: "COMPANYNAME");

            migrationBuilder.RenameColumn(
                name: "BUSINESS_TYPE",
                table: "PlatformLeads",
                newName: "BUSINESSTYPE");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_ADMIN_ID",
                table: "PlatformLeads",
                newName: "ASSIGNEDTOADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_LEADS_STATUS",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_LEADS_REQUESTED_AT",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_REQUESTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_LEADS_PARENT_LEAD_ID",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_PARENTLEADID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_LEADS_EMAIL_COMPANY_NAME_REQUESTED_AT",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_EMAIL_COMPANYNAME_REQUESTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_LEADS_EMAIL",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_EMAIL");

            migrationBuilder.RenameColumn(
                name: "USER_SUBSCRIPTION_ID",
                table: "PlatformCommissions",
                newName: "USERSUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_STRIPE_ACCOUNT_ID",
                table: "PlatformCommissions",
                newName: "TENANTSTRIPEACCOUNTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PlatformCommissions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_TRANSFER_ID",
                table: "PlatformCommissions",
                newName: "STRIPETRANSFERID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PAYMENT_INTENT_ID",
                table: "PlatformCommissions",
                newName: "STRIPEPAYMENTINTENTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_CHARGE_ID",
                table: "PlatformCommissions",
                newName: "STRIPECHARGEID");

            migrationBuilder.RenameColumn(
                name: "REFUNDED_AT",
                table: "PlatformCommissions",
                newName: "REFUNDEDAT");

            migrationBuilder.RenameColumn(
                name: "REFUNDED_AMOUNT",
                table: "PlatformCommissions",
                newName: "REFUNDEDAMOUNT");

            migrationBuilder.RenameColumn(
                name: "NET_AMOUNT",
                table: "PlatformCommissions",
                newName: "NETAMOUNT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PlatformCommissions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PlatformCommissions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PlatformCommissions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PlatformCommissions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GROSS_AMOUNT",
                table: "PlatformCommissions",
                newName: "GROSSAMOUNT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PlatformCommissions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PlatformCommissions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PlatformCommissions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PlatformCommissions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_RATE",
                table: "PlatformCommissions",
                newName: "COMMISSIONRATE");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_AMOUNT",
                table: "PlatformCommissions",
                newName: "COMMISSIONAMOUNT");

            migrationBuilder.RenameColumn(
                name: "COLLECTED_AT",
                table: "PlatformCommissions",
                newName: "COLLECTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_USER_SUBSCRIPTION_ID",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_USERSUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_STRIPE_ACCOUNT_ID",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_TENANTSTRIPEACCOUNTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_ID_CREATED_AT",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_TENANTID_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_TENANT_ID",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_STRIPE_PAYMENT_INTENT_ID",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_STRIPEPAYMENTINTENTID");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_STATUS",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PLATFORM_COMMISSIONS_IS_DELETED",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PendingSignupSessions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PAYMENT_INTENT_ID",
                table: "PendingSignupSessions",
                newName: "STRIPEPAYMENTINTENTID");

            migrationBuilder.RenameColumn(
                name: "SESSION_ID",
                table: "PendingSignupSessions",
                newName: "SESSIONID");

            migrationBuilder.RenameColumn(
                name: "PAYMENT_GATEWAY",
                table: "PendingSignupSessions",
                newName: "PAYMENTGATEWAY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PendingSignupSessions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PendingSignupSessions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PendingSignupSessions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PendingSignupSessions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "PendingSignupSessions",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "PendingSignupSessions",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PendingSignupSessions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PendingSignupSessions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PendingSignupSessions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PendingSignupSessions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONTACT_EMAIL",
                table: "PendingSignupSessions",
                newName: "CONTACTEMAIL");

            migrationBuilder.RenameColumn(
                name: "COMPANY_NAME",
                table: "PendingSignupSessions",
                newName: "COMPANYNAME");

            migrationBuilder.RenameColumn(
                name: "BILLING_CYCLE",
                table: "PendingSignupSessions",
                newName: "BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_STATUS_MODIFIED_AT_CREATED_AT",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_STATUS_MODIFIEDAT_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_STATUS_EXPIRES_AT_IS_DELETED",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_STATUS_EXPIRESAT_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_SESSION_ID",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_SESSIONID");

            migrationBuilder.RenameIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_IS_DELETED",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PENDING_SIGNUP_SESSIONS_CONTACT_EMAIL",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_CONTACTEMAIL");

            migrationBuilder.RenameColumn(
                name: "SAFE_METADATA_JSON",
                table: "PaymobEventLogs",
                newName: "SAFEMETADATAJSON");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_AT",
                table: "PaymobEventLogs",
                newName: "PROCESSEDAT");

            migrationBuilder.RenameColumn(
                name: "PAYMOB_EVENT_ID",
                table: "PaymobEventLogs",
                newName: "PAYMOBEVENTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PaymobEventLogs",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PaymobEventLogs",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PaymobEventLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PaymobEventLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENT_TYPE",
                table: "PaymobEventLogs",
                newName: "EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "PaymobEventLogs",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PaymobEventLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PaymobEventLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PaymobEventLogs",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PaymobEventLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPT_COUNT",
                table: "PaymobEventLogs",
                newName: "ATTEMPTCOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMOB_EVENT_LOGS_STATUS_PROCESSED_AT",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_STATUS_PROCESSEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMOB_EVENT_LOGS_PAYMOB_EVENT_ID",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_PAYMOBEVENTID");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMOB_EVENT_LOGS_IS_DELETED",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PaymentTransactions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REFUNDED_AT",
                table: "PaymentTransactions",
                newName: "REFUNDEDAT");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_AT",
                table: "PaymentTransactions",
                newName: "PROCESSEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PaymentTransactions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PaymentTransactions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PaymentTransactions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PaymentTransactions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICE_ID",
                table: "PaymentTransactions",
                newName: "INVOICEID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_TRANSACTION_ID",
                table: "PaymentTransactions",
                newName: "GATEWAYTRANSACTIONID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_RESPONSE",
                table: "PaymentTransactions",
                newName: "GATEWAYRESPONSE");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_CUSTOMER_ID",
                table: "PaymentTransactions",
                newName: "GATEWAYCUSTOMERID");

            migrationBuilder.RenameColumn(
                name: "FAILURE_REASON",
                table: "PaymentTransactions",
                newName: "FAILUREREASON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PaymentTransactions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PaymentTransactions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PaymentTransactions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PaymentTransactions",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMENT_TRANSACTIONS_TENANT_ID",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMENT_TRANSACTIONS_STATUS",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMENT_TRANSACTIONS_IS_DELETED",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_PAYMENT_TRANSACTIONS_INVOICE_ID",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_INVOICEID");

            migrationBuilder.RenameColumn(
                name: "OVERRIDE_ID",
                table: "OverrideCostAdjustments",
                newName: "OVERRIDEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OverrideCostAdjustments",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OverrideCostAdjustments",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OverrideCostAdjustments",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OverrideCostAdjustments",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OverrideCostAdjustments",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OverrideCostAdjustments",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OverrideCostAdjustments",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OverrideCostAdjustments",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "AMOUNT_USD",
                table: "OverrideCostAdjustments",
                newName: "AMOUNTUSD");

            migrationBuilder.RenameIndex(
                name: "IX_OVERRIDE_COST_ADJUSTMENTS_OVERRIDE_ID",
                table: "OverrideCostAdjustments",
                newName: "IX_OverrideCostAdjustments_OVERRIDEID");

            migrationBuilder.RenameIndex(
                name: "IX_OVERRIDE_COST_ADJUSTMENTS_IS_DELETED",
                table: "OverrideCostAdjustments",
                newName: "IX_OverrideCostAdjustments_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "RESOLVED_BY",
                table: "OperationalAlerts",
                newName: "RESOLVEDBY");

            migrationBuilder.RenameColumn(
                name: "RESOLVED_AT",
                table: "OperationalAlerts",
                newName: "RESOLVEDAT");

            migrationBuilder.RenameColumn(
                name: "RECOMMENDED_ACTION",
                table: "OperationalAlerts",
                newName: "RECOMMENDEDACTION");

            migrationBuilder.RenameColumn(
                name: "PAYLOAD_JSON",
                table: "OperationalAlerts",
                newName: "PAYLOADJSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OperationalAlerts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OperationalAlerts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OperationalAlerts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OperationalAlerts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OperationalAlerts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OperationalAlerts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OperationalAlerts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OperationalAlerts",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_OPERATIONAL_ALERTS_TYPE",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_OPERATIONAL_ALERTS_STATUS",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_OPERATIONAL_ALERTS_SEVERITY",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_SEVERITY");

            migrationBuilder.RenameIndex(
                name: "IX_OPERATIONAL_ALERTS_CREATED_AT",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "OnboardingQuestions",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "QUESTION_TYPE",
                table: "OnboardingQuestions",
                newName: "QUESTIONTYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OnboardingQuestions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OnboardingQuestions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MIN_SELECTIONS",
                table: "OnboardingQuestions",
                newName: "MINSELECTIONS");

            migrationBuilder.RenameColumn(
                name: "MAX_SELECTIONS",
                table: "OnboardingQuestions",
                newName: "MAXSELECTIONS");

            migrationBuilder.RenameColumn(
                name: "LABEL_EN",
                table: "OnboardingQuestions",
                newName: "LABELEN");

            migrationBuilder.RenameColumn(
                name: "LABEL_AR",
                table: "OnboardingQuestions",
                newName: "LABELAR");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "OnboardingQuestions",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_REQUIRED",
                table: "OnboardingQuestions",
                newName: "ISREQUIRED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OnboardingQuestions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OnboardingQuestions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_KEY",
                table: "OnboardingQuestions",
                newName: "ICONKEY");

            migrationBuilder.RenameColumn(
                name: "HINT_EN",
                table: "OnboardingQuestions",
                newName: "HINTEN");

            migrationBuilder.RenameColumn(
                name: "HINT_AR",
                table: "OnboardingQuestions",
                newName: "HINTAR");

            migrationBuilder.RenameColumn(
                name: "EDITION_CATEGORY_ID",
                table: "OnboardingQuestions",
                newName: "EDITIONCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "DEPENDS_ON_QUESTION_KEY",
                table: "OnboardingQuestions",
                newName: "DEPENDSONQUESTIONKEY");

            migrationBuilder.RenameColumn(
                name: "DEPENDS_ON_ANSWER_VALUE",
                table: "OnboardingQuestions",
                newName: "DEPENDSONANSWERVALUE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OnboardingQuestions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OnboardingQuestions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OnboardingQuestions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OnboardingQuestions",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_QUESTIONS_SORT_ORDER",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_QUESTIONS_KEY",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_QUESTIONS_IS_DELETED",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_QUESTIONS_EDITION_CATEGORY_ID",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_EDITIONCATEGORYID");

            migrationBuilder.RenameColumn(
                name: "SUBLABEL_EN",
                table: "OnboardingAnswerOptions",
                newName: "SUBLABELEN");

            migrationBuilder.RenameColumn(
                name: "SUBLABEL_AR",
                table: "OnboardingAnswerOptions",
                newName: "SUBLABELAR");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "OnboardingAnswerOptions",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "SIGNAL_WEIGHT",
                table: "OnboardingAnswerOptions",
                newName: "SIGNALWEIGHT");

            migrationBuilder.RenameColumn(
                name: "RELEVANCE_BOOST",
                table: "OnboardingAnswerOptions",
                newName: "RELEVANCEBOOST");

            migrationBuilder.RenameColumn(
                name: "ONBOARDING_QUESTION_ID",
                table: "OnboardingAnswerOptions",
                newName: "ONBOARDINGQUESTIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OnboardingAnswerOptions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OnboardingAnswerOptions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LABEL_EN",
                table: "OnboardingAnswerOptions",
                newName: "LABELEN");

            migrationBuilder.RenameColumn(
                name: "LABEL_AR",
                table: "OnboardingAnswerOptions",
                newName: "LABELAR");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OnboardingAnswerOptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OnboardingAnswerOptions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_KEY",
                table: "OnboardingAnswerOptions",
                newName: "ICONKEY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OnboardingAnswerOptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OnboardingAnswerOptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OnboardingAnswerOptions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OnboardingAnswerOptions",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_SORT_ORDER",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_ONBOARDING_QUESTION_ID_VALUE",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_ONBOARDINGQUESTIONID_VALUE");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTIONS_IS_DELETED",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "OnboardingAnswerOptionConditions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "OnboardingAnswerOptionConditions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MATCH_VALUES_RAW",
                table: "OnboardingAnswerOptionConditions",
                newName: "MATCHVALUESRAW");

            migrationBuilder.RenameColumn(
                name: "MATCH_MODE",
                table: "OnboardingAnswerOptionConditions",
                newName: "MATCHMODE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "OnboardingAnswerOptionConditions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "OnboardingAnswerOptionConditions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEPENDS_ON_QUESTION_KEY",
                table: "OnboardingAnswerOptionConditions",
                newName: "DEPENDSONQUESTIONKEY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "OnboardingAnswerOptionConditions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "OnboardingAnswerOptionConditions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "OnboardingAnswerOptionConditions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "OnboardingAnswerOptionConditions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ANSWER_OPTION_ID",
                table: "OnboardingAnswerOptionConditions",
                newName: "ANSWEROPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_IS_DELETED",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_DEPENDS_ON_QUESTION_KEY",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_DEPENDSONQUESTIONKEY");

            migrationBuilder.RenameIndex(
                name: "IX_ONBOARDING_ANSWER_OPTION_CONDITIONS_ANSWER_OPTION_ID",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_ANSWEROPTIONID");

            migrationBuilder.RenameColumn(
                name: "TEMPLATE_KEY",
                table: "LeadCommunicationLogs",
                newName: "TEMPLATEKEY");

            migrationBuilder.RenameColumn(
                name: "SENT_BY_ADMIN_NAME",
                table: "LeadCommunicationLogs",
                newName: "SENTBYADMINNAME");

            migrationBuilder.RenameColumn(
                name: "SENT_BY_ADMIN_ID",
                table: "LeadCommunicationLogs",
                newName: "SENTBYADMINID");

            migrationBuilder.RenameColumn(
                name: "SENT_AT",
                table: "LeadCommunicationLogs",
                newName: "SENTAT");

            migrationBuilder.RenameColumn(
                name: "SENDER_ROLE",
                table: "LeadCommunicationLogs",
                newName: "SENDERROLE");

            migrationBuilder.RenameColumn(
                name: "RECIPIENT_NAME",
                table: "LeadCommunicationLogs",
                newName: "RECIPIENTNAME");

            migrationBuilder.RenameColumn(
                name: "RECIPIENT_EMAIL",
                table: "LeadCommunicationLogs",
                newName: "RECIPIENTEMAIL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "LeadCommunicationLogs",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "LeadCommunicationLogs",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LEAD_ID",
                table: "LeadCommunicationLogs",
                newName: "LEADID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "LeadCommunicationLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "LeadCommunicationLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "LeadCommunicationLogs",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "LeadCommunicationLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "LeadCommunicationLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "LeadCommunicationLogs",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "LeadCommunicationLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BODY_TEXT",
                table: "LeadCommunicationLogs",
                newName: "BODYTEXT");

            migrationBuilder.RenameColumn(
                name: "BODY_HTML",
                table: "LeadCommunicationLogs",
                newName: "BODYHTML");

            migrationBuilder.RenameIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_BY_ADMIN_ID",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_SENTBYADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_AT",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_SENTAT");

            migrationBuilder.RenameIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_LEAD_ID",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_LEADID");

            migrationBuilder.RenameColumn(
                name: "TO_STATUS",
                table: "LeadActivities",
                newName: "TOSTATUS");

            migrationBuilder.RenameColumn(
                name: "OCCURRED_AT",
                table: "LeadActivities",
                newName: "OCCURREDAT");

            migrationBuilder.RenameColumn(
                name: "LEAD_ID",
                table: "LeadActivities",
                newName: "LEADID");

            migrationBuilder.RenameColumn(
                name: "FROM_STATUS",
                table: "LeadActivities",
                newName: "FROMSTATUS");

            migrationBuilder.RenameColumn(
                name: "ACTOR_NAME",
                table: "LeadActivities",
                newName: "ACTORNAME");

            migrationBuilder.RenameColumn(
                name: "ACTOR_ADMIN_ID",
                table: "LeadActivities",
                newName: "ACTORADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_LEAD_ACTIVITIES_LEAD_ID_OCCURRED_AT",
                table: "LeadActivities",
                newName: "IX_LeadActivities_LEADID_OCCURREDAT");

            migrationBuilder.RenameColumn(
                name: "UNIT_PRICE",
                table: "InvoiceLineItems",
                newName: "UNITPRICE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "InvoiceLineItems",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "InvoiceLineItems",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "InvoiceLineItems",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "InvoiceLineItems",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICE_ID",
                table: "InvoiceLineItems",
                newName: "INVOICEID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "InvoiceLineItems",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "InvoiceLineItems",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "InvoiceLineItems",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "InvoiceLineItems",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICE_LINE_ITEMS_IS_DELETED",
                table: "InvoiceLineItems",
                newName: "IX_InvoiceLineItems_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_INVOICE_LINE_ITEMS_INVOICE_ID",
                table: "InvoiceLineItems",
                newName: "IX_InvoiceLineItems_INVOICEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "GatewayPriceMappings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "GatewayPriceMappings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_VERIFIED_AT",
                table: "GatewayPriceMappings",
                newName: "LASTVERIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "GatewayPriceMappings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "GatewayPriceMappings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_PRODUCT_ID",
                table: "GatewayPriceMappings",
                newName: "GATEWAYPRODUCTID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_PLAN_ID",
                table: "GatewayPriceMappings",
                newName: "GATEWAYPLANID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_METADATA",
                table: "GatewayPriceMappings",
                newName: "GATEWAYMETADATA");

            migrationBuilder.RenameColumn(
                name: "EDITION_PRICE_ID",
                table: "GatewayPriceMappings",
                newName: "EDITIONPRICEID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "GatewayPriceMappings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "GatewayPriceMappings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "GatewayPriceMappings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "GatewayPriceMappings",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PRODUCT_ID",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_GATEWAYPRODUCTID");

            migrationBuilder.RenameIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_GATEWAY_PLAN_ID",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_GATEWAYPLANID");

            migrationBuilder.RenameIndex(
                name: "IX_GATEWAY_PRICE_MAPPINGS_EDITION_PRICE_ID_GATEWAY",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_EDITIONPRICEID_GATEWAY");

            migrationBuilder.RenameColumn(
                name: "VERSION_NUMBER",
                table: "EditionVersions",
                newName: "VERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "SCHEDULED_AT",
                table: "EditionVersions",
                newName: "SCHEDULEDAT");

            migrationBuilder.RenameColumn(
                name: "ROLLOUT_STRATEGY",
                table: "EditionVersions",
                newName: "ROLLOUTSTRATEGY");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_BY",
                table: "EditionVersions",
                newName: "PUBLISHEDBY");

            migrationBuilder.RenameColumn(
                name: "PRICING_SNAPSHOT_JSON",
                table: "EditionVersions",
                newName: "PRICINGSNAPSHOTJSON");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EditionVersions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EditionVersions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EditionVersions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EditionVersions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FEATURE_VALUES_JSON",
                table: "EditionVersions",
                newName: "FEATUREVALUESJSON");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "EditionVersions",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EditionVersions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EditionVersions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EditionVersions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EditionVersions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "EditionVersions",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "CHANGE_NOTES",
                table: "EditionVersions",
                newName: "CHANGENOTES");

            migrationBuilder.RenameColumn(
                name: "CANCELED_AT",
                table: "EditionVersions",
                newName: "CANCELEDAT");

            migrationBuilder.RenameColumn(
                name: "CANARY_PERCENTAGE",
                table: "EditionVersions",
                newName: "CANARYPERCENTAGE");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_VERSIONS_STATUS",
                table: "EditionVersions",
                newName: "IX_EditionVersions_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_VERSIONS_IS_DELETED",
                table: "EditionVersions",
                newName: "IX_EditionVersions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_VERSIONS_EDITION_ID_VERSION_NUMBER",
                table: "EditionVersions",
                newName: "IX_EditionVersions_EDITIONID_VERSIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "VALID_UNTIL",
                table: "EditionPromotions",
                newName: "VALIDUNTIL");

            migrationBuilder.RenameColumn(
                name: "VALID_FROM",
                table: "EditionPromotions",
                newName: "VALIDFROM");

            migrationBuilder.RenameColumn(
                name: "SYNC_STATUS",
                table: "EditionPromotions",
                newName: "SYNCSTATUS");

            migrationBuilder.RenameColumn(
                name: "SYNC_ERROR",
                table: "EditionPromotions",
                newName: "SYNCERROR");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PROMOTION_CODE_ID",
                table: "EditionPromotions",
                newName: "STRIPEPROMOTIONCODEID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_COUPON_ID",
                table: "EditionPromotions",
                newName: "STRIPECOUPONID");

            migrationBuilder.RenameColumn(
                name: "REQUIRES_CODE",
                table: "EditionPromotions",
                newName: "REQUIRESCODE");

            migrationBuilder.RenameColumn(
                name: "PROMO_CODE",
                table: "EditionPromotions",
                newName: "PROMOCODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EditionPromotions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EditionPromotions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_REDEMPTIONS",
                table: "EditionPromotions",
                newName: "MAXREDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "LAST_SYNCED_AT",
                table: "EditionPromotions",
                newName: "LASTSYNCEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EditionPromotions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EditionPromotions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIRST_TIME_ONLY",
                table: "EditionPromotions",
                newName: "FIRSTTIMEONLY");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "EditionPromotions",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DURATION_TYPE",
                table: "EditionPromotions",
                newName: "DURATIONTYPE");

            migrationBuilder.RenameColumn(
                name: "DURATION_MONTHS",
                table: "EditionPromotions",
                newName: "DURATIONMONTHS");

            migrationBuilder.RenameColumn(
                name: "DURATION_DAYS",
                table: "EditionPromotions",
                newName: "DURATIONDAYS");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_VALUE",
                table: "EditionPromotions",
                newName: "DISCOUNTVALUE");

            migrationBuilder.RenameColumn(
                name: "DISCOUNT_CURRENCY",
                table: "EditionPromotions",
                newName: "DISCOUNTCURRENCY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EditionPromotions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EditionPromotions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CURRENT_REDEMPTIONS",
                table: "EditionPromotions",
                newName: "CURRENTREDEMPTIONS");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EditionPromotions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EditionPromotions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "APPLICABLE_CYCLE",
                table: "EditionPromotions",
                newName: "APPLICABLECYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PROMOTIONS_SYNC_STATUS",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_SYNCSTATUS");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PROMOTIONS_STRIPE_COUPON_ID",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_STRIPECOUPONID");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PROMOTIONS_IS_DELETED",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PROMOTIONS_IS_ACTIVE",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_ISACTIVE");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PROMOTIONS_EDITION_ID",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_EDITIONID");

            migrationBuilder.RenameColumn(
                name: "STRIPE_PRICE_ID",
                table: "EditionPrices",
                newName: "STRIPEPRICEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EditionPrices",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EditionPrices",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EditionPrices",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EditionPrices",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "EditionPrices",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EditionPrices",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EditionPrices",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EditionPrices",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EditionPrices",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BILLING_CYCLE",
                table: "EditionPrices",
                newName: "BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PRICES_IS_DELETED",
                table: "EditionPrices",
                newName: "IX_EditionPrices_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PRICES_EDITION_ID_CURRENCY_BILLING_CYCLE",
                table: "EditionPrices",
                newName: "IX_EditionPrices_EDITIONID_CURRENCY_BILLINGCYCLE");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_PRICES_EDITION_ID",
                table: "EditionPrices",
                newName: "IX_EditionPrices_EDITIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EditionFeatures",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EditionFeatures",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_HIGHLIGHT",
                table: "EditionFeatures",
                newName: "ISHIGHLIGHT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EditionFeatures",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EditionFeatures",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HIGHLIGHT_ORDER",
                table: "EditionFeatures",
                newName: "HIGHLIGHTORDER");

            migrationBuilder.RenameColumn(
                name: "FEATURE_ID",
                table: "EditionFeatures",
                newName: "FEATUREID");

            migrationBuilder.RenameColumn(
                name: "EDITION_ID",
                table: "EditionFeatures",
                newName: "EDITIONID");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_LABEL_EN",
                table: "EditionFeatures",
                newName: "DISPLAYLABELEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_LABEL_AR",
                table: "EditionFeatures",
                newName: "DISPLAYLABELAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EditionFeatures",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EditionFeatures",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EditionFeatures",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EditionFeatures",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_FEATURES_IS_DELETED",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_FEATURES_FEATURE_ID",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_FEATUREID");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_FEATURES_EDITION_ID_FEATURE_ID",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_EDITIONID_FEATUREID");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_FEATURES_EDITION_ID",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_EDITIONID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "EditionCategories",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EditionCategories",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EditionCategories",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SYSTEM",
                table: "EditionCategories",
                newName: "ISSYSTEM");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EditionCategories",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EditionCategories",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ICON_KEY",
                table: "EditionCategories",
                newName: "ICONKEY");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_EN",
                table: "EditionCategories",
                newName: "DISPLAYNAMEEN");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME_AR",
                table: "EditionCategories",
                newName: "DISPLAYNAMEAR");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "EditionCategories",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EditionCategories",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EditionCategories",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EditionCategories",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EditionCategories",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_CATEGORIES_SORT_ORDER",
                table: "EditionCategories",
                newName: "IX_EditionCategories_SORTORDER");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_CATEGORIES_NAME",
                table: "EditionCategories",
                newName: "IX_EditionCategories_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_EDITION_CATEGORIES_IS_DELETED",
                table: "EditionCategories",
                newName: "IX_EditionCategories_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "DUNNINGNOTIFICATIONS",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "DUNNINGNOTIFICATIONS",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "SENT_TO_EMAIL",
                table: "DUNNINGNOTIFICATIONS",
                newName: "SENTTOEMAIL");

            migrationBuilder.RenameColumn(
                name: "SENT_AT",
                table: "DUNNINGNOTIFICATIONS",
                newName: "SENTAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DUNNINGNOTIFICATIONS",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DUNNINGNOTIFICATIONS",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DUNNINGNOTIFICATIONS",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DUNNINGNOTIFICATIONS",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DUNNINGNOTIFICATIONS",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DUNNINGNOTIFICATIONS",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DUNNINGNOTIFICATIONS",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DUNNINGNOTIFICATIONS",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ConnectPlatformSettings",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ConnectPlatformSettings",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ConnectPlatformSettings",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ConnectPlatformSettings",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GLOBAL_COMMISSION_RATE",
                table: "ConnectPlatformSettings",
                newName: "GLOBALCOMMISSIONRATE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ConnectPlatformSettings",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ConnectPlatformSettings",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_PAYOUT_DELAY_DAYS",
                table: "ConnectPlatformSettings",
                newName: "DEFAULTPAYOUTDELAYDAYS");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ConnectPlatformSettings",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ConnectPlatformSettings",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONNECT_ENABLED",
                table: "ConnectPlatformSettings",
                newName: "CONNECTENABLED");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_INVOICE_THRESHOLD_AMOUNT",
                table: "ConnectPlatformSettings",
                newName: "COMMISSIONINVOICETHRESHOLDAMOUNT");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_INVOICE_GRACE_DAYS",
                table: "ConnectPlatformSettings",
                newName: "COMMISSIONINVOICEGRACEDAYS");

            migrationBuilder.RenameIndex(
                name: "IX_CONNECT_PLATFORM_SETTINGS_IS_DELETED",
                table: "ConnectPlatformSettings",
                newName: "IX_ConnectPlatformSettings_ISDELETED");

            migrationBuilder.RenameColumn(
                name: "USER_SUBSCRIPTION_ID",
                table: "CommissionLedgerEntries",
                newName: "USERSUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "CommissionLedgerEntries",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PAYMENT_TRANSACTION_ID",
                table: "CommissionLedgerEntries",
                newName: "PAYMENTTRANSACTIONID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "CommissionLedgerEntries",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "CommissionLedgerEntries",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "CommissionLedgerEntries",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "CommissionLedgerEntries",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GROSS_AMOUNT",
                table: "CommissionLedgerEntries",
                newName: "GROSSAMOUNT");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_TRANSACTION_ID",
                table: "CommissionLedgerEntries",
                newName: "GATEWAYTRANSACTIONID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "CommissionLedgerEntries",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "CommissionLedgerEntries",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "CommissionLedgerEntries",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "CommissionLedgerEntries",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_RATE",
                table: "CommissionLedgerEntries",
                newName: "COMMISSIONRATE");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_INVOICE_ID",
                table: "CommissionLedgerEntries",
                newName: "COMMISSIONINVOICEID");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_AMOUNT",
                table: "CommissionLedgerEntries",
                newName: "COMMISSIONAMOUNT");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_TENANT_ID_STATUS",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_TENANTID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_STATUS",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_GATEWAY_TRANSACTION_ID",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_GATEWAYTRANSACTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_LEDGER_ENTRIES_COMMISSION_INVOICE_ID",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID");

            migrationBuilder.RenameColumn(
                name: "TOTAL_COMMISSION",
                table: "CommissionInvoices",
                newName: "TOTALCOMMISSION");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "CommissionInvoices",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SEQUENCE_NUMBER",
                table: "CommissionInvoices",
                newName: "SEQUENCENUMBER");

            migrationBuilder.RenameColumn(
                name: "PERIOD_START",
                table: "CommissionInvoices",
                newName: "PERIODSTART");

            migrationBuilder.RenameColumn(
                name: "PERIOD_END",
                table: "CommissionInvoices",
                newName: "PERIODEND");

            migrationBuilder.RenameColumn(
                name: "PAID_AT",
                table: "CommissionInvoices",
                newName: "PAIDAT");

            migrationBuilder.RenameColumn(
                name: "NEXT_RETRY_AT",
                table: "CommissionInvoices",
                newName: "NEXTRETRYAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "CommissionInvoices",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "CommissionInvoices",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_CHARGE_FAILURE_REASON",
                table: "CommissionInvoices",
                newName: "LASTCHARGEFAILUREREASON");

            migrationBuilder.RenameColumn(
                name: "LAST_CHARGE_ATTEMPT_AT",
                table: "CommissionInvoices",
                newName: "LASTCHARGEATTEMPTAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "CommissionInvoices",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "CommissionInvoices",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INVOICE_NUMBER",
                table: "CommissionInvoices",
                newName: "INVOICENUMBER");

            migrationBuilder.RenameColumn(
                name: "DUE_DATE",
                table: "CommissionInvoices",
                newName: "DUEDATE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "CommissionInvoices",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "CommissionInvoices",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "CommissionInvoices",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "CommissionInvoices",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CHARGE_GATEWAY_TX_ID",
                table: "CommissionInvoices",
                newName: "CHARGEGATEWAYTXID");

            migrationBuilder.RenameColumn(
                name: "CHARGE_GATEWAY",
                table: "CommissionInvoices",
                newName: "CHARGEGATEWAY");

            migrationBuilder.RenameColumn(
                name: "AUTO_CHARGE_ATTEMPTS",
                table: "CommissionInvoices",
                newName: "AUTOCHARGEATTEMPTS");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_INVOICES_TENANT_ID_STATUS",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_TENANTID_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_INVOICES_STATUS_NEXT_RETRY_AT",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_STATUS_NEXTRETRYAT");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_INVOICES_INVOICE_NUMBER",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_INVOICENUMBER");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "CommissionChargeAttempts",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "CommissionChargeAttempts",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "CommissionChargeAttempts",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_RECONCILED_AT",
                table: "CommissionChargeAttempts",
                newName: "LASTRECONCILEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "CommissionChargeAttempts",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "CommissionChargeAttempts",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCY_KEY",
                table: "CommissionChargeAttempts",
                newName: "IDEMPOTENCYKEY");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_TRANSACTION_ID",
                table: "CommissionChargeAttempts",
                newName: "GATEWAYTRANSACTIONID");

            migrationBuilder.RenameColumn(
                name: "GATEWAY_ORDER_ID",
                table: "CommissionChargeAttempts",
                newName: "GATEWAYORDERID");

            migrationBuilder.RenameColumn(
                name: "FAILURE_REASON",
                table: "CommissionChargeAttempts",
                newName: "FAILUREREASON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "CommissionChargeAttempts",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "CommissionChargeAttempts",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "CommissionChargeAttempts",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "CommissionChargeAttempts",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONCURRENCY_STAMP",
                table: "CommissionChargeAttempts",
                newName: "CONCURRENCYSTAMP");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "CommissionChargeAttempts",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "COMMISSION_INVOICE_ID",
                table: "CommissionChargeAttempts",
                newName: "COMMISSIONINVOICEID");

            migrationBuilder.RenameColumn(
                name: "CHARGE_STARTED_AT",
                table: "CommissionChargeAttempts",
                newName: "CHARGESTARTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_TENANT_ID",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_STATUS_CHARGE_STARTED_AT",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_STATUS_CHARGESTARTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_IS_DELETED",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_IDEMPOTENCY_KEY",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_IDEMPOTENCYKEY");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_TRANSACTION_ID",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_GATEWAYTRANSACTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_GATEWAY_ORDER_ID",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_GATEWAYORDERID");

            migrationBuilder.RenameIndex(
                name: "IX_COMMISSION_CHARGE_ATTEMPTS_COMMISSION_INVOICE_ID_SEQUENCE",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_COMMISSIONINVOICEID_SEQUENCE");

            migrationBuilder.RenameColumn(
                name: "USER_LOGIN_COUNT",
                table: "AnalyticsSnapshots",
                newName: "USERLOGINCOUNT");

            migrationBuilder.RenameColumn(
                name: "TRIAL_SUBSCRIPTIONS",
                table: "AnalyticsSnapshots",
                newName: "TRIALSUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "TRIAL_CONVERSIONS",
                table: "AnalyticsSnapshots",
                newName: "TRIALCONVERSIONS");

            migrationBuilder.RenameColumn(
                name: "TOTAL_USER_COUNT",
                table: "AnalyticsSnapshots",
                newName: "TOTALUSERCOUNT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_REVENUE",
                table: "AnalyticsSnapshots",
                newName: "TOTALREVENUE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AnalyticsSnapshots",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_HEALTH_SCORE",
                table: "AnalyticsSnapshots",
                newName: "PREVIOUSHEALTHSCORE");

            migrationBuilder.RenameColumn(
                name: "NEW_SUBSCRIPTIONS",
                table: "AnalyticsSnapshots",
                newName: "NEWSUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "MRR_START",
                table: "AnalyticsSnapshots",
                newName: "MRRSTART");

            migrationBuilder.RenameColumn(
                name: "MRR_REACTIVATION",
                table: "AnalyticsSnapshots",
                newName: "MRRREACTIVATION");

            migrationBuilder.RenameColumn(
                name: "MRR_NEW",
                table: "AnalyticsSnapshots",
                newName: "MRRNEW");

            migrationBuilder.RenameColumn(
                name: "MRR_EXPANSION",
                table: "AnalyticsSnapshots",
                newName: "MRREXPANSION");

            migrationBuilder.RenameColumn(
                name: "MRR_END",
                table: "AnalyticsSnapshots",
                newName: "MRREND");

            migrationBuilder.RenameColumn(
                name: "MRR_CONTRACTION",
                table: "AnalyticsSnapshots",
                newName: "MRRCONTRACTION");

            migrationBuilder.RenameColumn(
                name: "MRR_CHURN",
                table: "AnalyticsSnapshots",
                newName: "MRRCHURN");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AnalyticsSnapshots",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AnalyticsSnapshots",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AnalyticsSnapshots",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AnalyticsSnapshots",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "HEALTH_SCORE",
                table: "AnalyticsSnapshots",
                newName: "HEALTHSCORE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AnalyticsSnapshots",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AnalyticsSnapshots",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AnalyticsSnapshots",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AnalyticsSnapshots",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CHURNED_SUBSCRIPTIONS",
                table: "AnalyticsSnapshots",
                newName: "CHURNEDSUBSCRIPTIONS");

            migrationBuilder.RenameColumn(
                name: "AT_RISK_NOTIFIED",
                table: "AnalyticsSnapshots",
                newName: "ATRISKNOTIFIED");

            migrationBuilder.RenameColumn(
                name: "API_CALL_COUNT",
                table: "AnalyticsSnapshots",
                newName: "APICALLCOUNT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_LOGIN_COUNT",
                table: "AnalyticsSnapshots",
                newName: "ADMINLOGINCOUNT");

            migrationBuilder.RenameColumn(
                name: "ACTIVE_USER_COUNT",
                table: "AnalyticsSnapshots",
                newName: "ACTIVEUSERCOUNT");

            migrationBuilder.RenameColumn(
                name: "ACTIVE_SUBSCRIPTIONS",
                table: "AnalyticsSnapshots",
                newName: "ACTIVESUBSCRIPTIONS");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID_MONTH",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_TENANTID_MONTH");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_TENANT_ID",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_MONTH",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_MONTH");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_IS_DELETED",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_SNAPSHOTS_HEALTH_SCORE",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_HEALTHSCORE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AnalyticsReportPreferences",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AnalyticsReportPreferences",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_SENT_AT",
                table: "AnalyticsReportPreferences",
                newName: "LASTSENTAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AnalyticsReportPreferences",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AnalyticsReportPreferences",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "INCLUDE_TENANT_BREAKDOWN",
                table: "AnalyticsReportPreferences",
                newName: "INCLUDETENANTBREAKDOWN");

            migrationBuilder.RenameColumn(
                name: "INCLUDE_HEALTH_SCORES",
                table: "AnalyticsReportPreferences",
                newName: "INCLUDEHEALTHSCORES");

            migrationBuilder.RenameColumn(
                name: "INCLUDE_FORECASTING",
                table: "AnalyticsReportPreferences",
                newName: "INCLUDEFORECASTING");

            migrationBuilder.RenameColumn(
                name: "INCLUDE_COHORT_ANALYSIS",
                table: "AnalyticsReportPreferences",
                newName: "INCLUDECOHORTANALYSIS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AnalyticsReportPreferences",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AnalyticsReportPreferences",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AnalyticsReportPreferences",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AnalyticsReportPreferences",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ADMIN_ID",
                table: "AnalyticsReportPreferences",
                newName: "ADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_IS_DELETED",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_ISDELETED");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_CADENCE",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_CADENCE");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_REPORT_PREFERENCES_ADMIN_ID",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_ADMINID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Invoices",
                table: "Invoices",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Features",
                table: "Features",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Editions",
                table: "Editions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserSubscriptions",
                table: "UserSubscriptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TRIALSNAPSHOTS",
                table: "TRIALSNAPSHOTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TrialNotifications",
                table: "TrialNotifications",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantSubscriptions",
                table: "TenantSubscriptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantStripeAccounts",
                table: "TenantStripeAccounts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlans",
                table: "TenantPlans",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanVersions",
                table: "TenantPlanVersions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanPromotions",
                table: "TenantPlanPromotions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanPrices",
                table: "TenantPlanPrices",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanFeatures",
                table: "TenantPlanFeatures",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPaymentGateways",
                table: "TenantPaymentGateways",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantFeatureOverrides",
                table: "TenantFeatureOverrides",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantFeatureDefinitions",
                table: "TenantFeatureDefinitions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StripeEventLogs",
                table: "StripeEventLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupWelcomeContents",
                table: "SignupWelcomeContents",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupTrustMarks",
                table: "SignupTrustMarks",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupSessionAnswers",
                table: "SignupSessionAnswers",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupCustomerLogos",
                table: "SignupCustomerLogos",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupContentSettings",
                table: "SignupContentSettings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RecurringBillingAttempts",
                table: "RecurringBillingAttempts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RecommendationRules",
                table: "RecommendationRules",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QuotaCounters",
                table: "QuotaCounters",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PromotionRedemptions",
                table: "PromotionRedemptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformLeads",
                table: "PlatformLeads",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformCommissions",
                table: "PlatformCommissions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PendingSignupSessions",
                table: "PendingSignupSessions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PaymobEventLogs",
                table: "PaymobEventLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PaymentTransactions",
                table: "PaymentTransactions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OverrideCostAdjustments",
                table: "OverrideCostAdjustments",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OperationalAlerts",
                table: "OperationalAlerts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingQuestions",
                table: "OnboardingQuestions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingAnswerOptions",
                table: "OnboardingAnswerOptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingAnswerOptionConditions",
                table: "OnboardingAnswerOptionConditions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LeadCommunicationLogs",
                table: "LeadCommunicationLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LeadActivities",
                table: "LeadActivities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_InvoiceLineItems",
                table: "InvoiceLineItems",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_GatewayPriceMappings",
                table: "GatewayPriceMappings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionVersions",
                table: "EditionVersions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionPromotions",
                table: "EditionPromotions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionPrices",
                table: "EditionPrices",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionFeatures",
                table: "EditionFeatures",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionCategories",
                table: "EditionCategories",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DUNNINGNOTIFICATIONS",
                table: "DUNNINGNOTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConnectPlatformSettings",
                table: "ConnectPlatformSettings",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionLedgerEntries",
                table: "CommissionLedgerEntries",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionInvoices",
                table: "CommissionInvoices",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionChargeAttempts",
                table: "CommissionChargeAttempts",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsSnapshots",
                table: "AnalyticsSnapshots",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsReportPreferences",
                table: "AnalyticsReportPreferences",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions",
                column: "GATEWAYTRANSACTIONID",
                unique: true,
                filter: "\"GATEWAYTRANSACTIONID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions",
                columns: new[] { "EDITIONID", "PROMOCODE" },
                unique: true,
                filter: "\"PROMOCODE\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionChargeAttempts_CommissionInvoices_COMMISSIONINVOICEID",
                table: "CommissionChargeAttempts",
                column: "COMMISSIONINVOICEID",
                principalTable: "CommissionInvoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID",
                table: "CommissionLedgerEntries",
                column: "COMMISSIONINVOICEID",
                principalTable: "CommissionInvoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionFeatures_Editions_EDITIONID",
                table: "EditionFeatures",
                column: "EDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionFeatures_Features_FEATUREID",
                table: "EditionFeatures",
                column: "FEATUREID",
                principalTable: "Features",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionPrices_Editions_EDITIONID",
                table: "EditionPrices",
                column: "EDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionPromotions_Editions_EDITIONID",
                table: "EditionPromotions",
                column: "EDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_EditionCategories_EDITIONCATEGORYID",
                table: "Editions",
                column: "EDITIONCATEGORYID",
                principalTable: "EditionCategories",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_Editions_FALLBACKEDITIONID",
                table: "Editions",
                column: "FALLBACKEDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionVersions_Editions_EDITIONID",
                table: "EditionVersions",
                column: "EDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GatewayPriceMappings_EditionPrices_EDITIONPRICEID",
                table: "GatewayPriceMappings",
                column: "EDITIONPRICEID",
                principalTable: "EditionPrices",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLineItems_Invoices_INVOICEID",
                table: "InvoiceLineItems",
                column: "INVOICEID",
                principalTable: "Invoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_TenantSubscriptions_SUBSCRIPTIONID",
                table: "Invoices",
                column: "SUBSCRIPTIONID",
                principalTable: "TenantSubscriptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeadActivities_PlatformLeads_LEADID",
                table: "LeadActivities",
                column: "LEADID",
                principalTable: "PlatformLeads",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_LEADID",
                table: "LeadCommunicationLogs",
                column: "LEADID",
                principalTable: "PlatformLeads",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_ANSWEROPTIONID",
                table: "OnboardingAnswerOptionConditions",
                column: "ANSWEROPTIONID",
                principalTable: "OnboardingAnswerOptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingAnswerOptions_OnboardingQuestions_ONBOARDINGQUESTIONID",
                table: "OnboardingAnswerOptions",
                column: "ONBOARDINGQUESTIONID",
                principalTable: "OnboardingQuestions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingQuestions_EditionCategories_EDITIONCATEGORYID",
                table: "OnboardingQuestions",
                column: "EDITIONCATEGORYID",
                principalTable: "EditionCategories",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                principalTable: "TenantFeatureOverrides",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions",
                column: "INVOICEID",
                principalTable: "Invoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformCommissions_TenantStripeAccounts_TENANTSTRIPEACCOUNTID",
                table: "PlatformCommissions",
                column: "TENANTSTRIPEACCOUNTID",
                principalTable: "TenantStripeAccounts",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformCommissions_UserSubscriptions_USERSUBSCRIPTIONID",
                table: "PlatformCommissions",
                column: "USERSUBSCRIPTIONID",
                principalTable: "UserSubscriptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads",
                column: "PARENTLEADID",
                principalTable: "PlatformLeads",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PromotionRedemptions_EditionPromotions_PROMOTIONID",
                table: "PromotionRedemptions",
                column: "PROMOTIONID",
                principalTable: "EditionPromotions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RecommendationRules_EditionCategories_EDITIONCATEGORYID",
                table: "RecommendationRules",
                column: "EDITIONCATEGORYID",
                principalTable: "EditionCategories",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RecommendationRules_Editions_RECOMMENDEDEDITIONID",
                table: "RecommendationRules",
                column: "RECOMMENDEDEDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureOverrides_Features_FEATUREID",
                table: "TenantFeatureOverrides",
                column: "FEATUREID",
                principalTable: "Features",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                column: "TENANTFEATUREDEFINITIONID",
                principalTable: "TenantFeatureDefinitions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantPlans_TENANTPLANID",
                table: "TenantPlanFeatures",
                column: "TENANTPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanPrices_TenantPlans_TENANTPLANID",
                table: "TenantPlanPrices",
                column: "TENANTPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanPromotions_TenantPlans_TENANTPLANID",
                table: "TenantPlanPromotions",
                column: "TENANTPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlans_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans",
                column: "FALLBACKPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanVersions_TenantPlans_TENANTPLANID",
                table: "TenantPlanVersions",
                column: "TENANTPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                column: "DOWNGRADEDFROMEDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_EDITIONID",
                table: "TenantSubscriptions",
                column: "EDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TRIALSNAPSHOTS_TenantSubscriptions_SUBSCRIPTIONID",
                table: "TRIALSNAPSHOTS",
                column: "SUBSCRIPTIONID",
                principalTable: "TenantSubscriptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_PROMOTIONID",
                table: "UserSubscriptions",
                column: "PROMOTIONID",
                principalTable: "TenantPlanPromotions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlans_TENANTPLANID",
                table: "UserSubscriptions",
                column: "TENANTPLANID",
                principalTable: "TenantPlans",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
