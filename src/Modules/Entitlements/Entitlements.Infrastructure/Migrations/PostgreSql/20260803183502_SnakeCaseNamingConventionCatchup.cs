using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "FK_CommissionChargeAttempts_CommissionInvoices_commission_invo~",
                table: "CommissionChargeAttempts");

            migrationBuilder.DropForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invoi~",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionFeatures_Editions_edition_id",
                table: "EditionFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionFeatures_Features_feature_id",
                table: "EditionFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionPrices_Editions_edition_id",
                table: "EditionPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionPromotions_Editions_edition_id",
                table: "EditionPromotions");

            migrationBuilder.DropForeignKey(
                name: "FK_Editions_EditionCategories_edition_category_id",
                table: "Editions");

            migrationBuilder.DropForeignKey(
                name: "FK_Editions_Editions_fallback_edition_id",
                table: "Editions");

            migrationBuilder.DropForeignKey(
                name: "FK_EditionVersions_Editions_edition_id",
                table: "EditionVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_GatewayPriceMappings_EditionPrices_edition_price_id",
                table: "GatewayPriceMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLineItems_Invoices_invoice_id",
                table: "InvoiceLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_TenantSubscriptions_subscription_id",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_LeadActivities_PlatformLeads_lead_id",
                table: "LeadActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_lead_id",
                table: "LeadCommunicationLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_an~",
                table: "OnboardingAnswerOptionConditions");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingAnswerOptions_OnboardingQuestions_onboarding_ques~",
                table: "OnboardingAnswerOptions");

            migrationBuilder.DropForeignKey(
                name: "FK_OnboardingQuestions_EditionCategories_edition_category_id",
                table: "OnboardingQuestions");

            migrationBuilder.DropForeignKey(
                name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_override_id",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransactions_Invoices_invoice_id",
                table: "PaymentTransactions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformCommissions_TenantStripeAccounts_tenant_stripe_acco~",
                table: "PlatformCommissions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformCommissions_UserSubscriptions_user_subscription_id",
                table: "PlatformCommissions");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_parent_lead_id",
                table: "PlatformLeads");

            migrationBuilder.DropForeignKey(
                name: "FK_PromotionRedemptions_EditionPromotions_promotion_id",
                table: "PromotionRedemptions");

            migrationBuilder.DropForeignKey(
                name: "FK_RecommendationRules_EditionCategories_edition_category_id",
                table: "RecommendationRules");

            migrationBuilder.DropForeignKey(
                name: "FK_RecommendationRules_Editions_recommended_edition_id",
                table: "RecommendationRules");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantFeatureOverrides_Features_feature_id",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_tenant_feature_~",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanFeatures_TenantPlans_tenant_plan_id",
                table: "TenantPlanFeatures");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanPrices_TenantPlans_tenant_plan_id",
                table: "TenantPlanPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanPromotions_TenantPlans_tenant_plan_id",
                table: "TenantPlanPromotions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlans_TenantPlans_fallback_plan_id",
                table: "TenantPlans");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantPlanVersions_TenantPlans_tenant_plan_id",
                table: "TenantPlanVersions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_downgraded_from_edition_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_edition_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_trial_snapshots_TenantSubscriptions_subscription_id",
                table: "trial_snapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_promotion_id",
                table: "UserSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_UserSubscriptions_TenantPlans_tenant_plan_id",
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
                newName: "invoices");

            migrationBuilder.RenameTable(
                name: "Features",
                newName: "features");

            migrationBuilder.RenameTable(
                name: "Editions",
                newName: "editions");

            migrationBuilder.RenameTable(
                name: "UserSubscriptions",
                newName: "user_subscriptions");

            migrationBuilder.RenameTable(
                name: "TrialNotifications",
                newName: "trial_notifications");

            migrationBuilder.RenameTable(
                name: "TenantSubscriptions",
                newName: "tenant_subscriptions");

            migrationBuilder.RenameTable(
                name: "TenantStripeAccounts",
                newName: "tenant_stripe_accounts");

            migrationBuilder.RenameTable(
                name: "TenantPlanVersions",
                newName: "tenant_plan_versions");

            migrationBuilder.RenameTable(
                name: "TenantPlans",
                newName: "tenant_plans");

            migrationBuilder.RenameTable(
                name: "TenantPlanPromotions",
                newName: "tenant_plan_promotions");

            migrationBuilder.RenameTable(
                name: "TenantPlanPrices",
                newName: "tenant_plan_prices");

            migrationBuilder.RenameTable(
                name: "TenantPlanFeatures",
                newName: "tenant_plan_features");

            migrationBuilder.RenameTable(
                name: "TenantPaymentGateways",
                newName: "tenant_payment_gateways");

            migrationBuilder.RenameTable(
                name: "TenantFeatureOverrides",
                newName: "tenant_feature_overrides");

            migrationBuilder.RenameTable(
                name: "TenantFeatureDefinitions",
                newName: "tenant_feature_definitions");

            migrationBuilder.RenameTable(
                name: "StripeEventLogs",
                newName: "stripe_event_logs");

            migrationBuilder.RenameTable(
                name: "SignupWelcomeContents",
                newName: "signup_welcome_contents");

            migrationBuilder.RenameTable(
                name: "SignupTrustMarks",
                newName: "signup_trust_marks");

            migrationBuilder.RenameTable(
                name: "SignupSessionAnswers",
                newName: "signup_session_answers");

            migrationBuilder.RenameTable(
                name: "SignupCustomerLogos",
                newName: "signup_customer_logos");

            migrationBuilder.RenameTable(
                name: "SignupContentSettings",
                newName: "signup_content_settings");

            migrationBuilder.RenameTable(
                name: "RecurringBillingAttempts",
                newName: "recurring_billing_attempts");

            migrationBuilder.RenameTable(
                name: "RecommendationRules",
                newName: "recommendation_rules");

            migrationBuilder.RenameTable(
                name: "QuotaCounters",
                newName: "quota_counters");

            migrationBuilder.RenameTable(
                name: "PromotionRedemptions",
                newName: "promotion_redemptions");

            migrationBuilder.RenameTable(
                name: "PlatformLeads",
                newName: "platform_leads");

            migrationBuilder.RenameTable(
                name: "PlatformCommissions",
                newName: "platform_commissions");

            migrationBuilder.RenameTable(
                name: "PendingSignupSessions",
                newName: "pending_signup_sessions");

            migrationBuilder.RenameTable(
                name: "PaymobEventLogs",
                newName: "paymob_event_logs");

            migrationBuilder.RenameTable(
                name: "PaymentTransactions",
                newName: "payment_transactions");

            migrationBuilder.RenameTable(
                name: "OverrideCostAdjustments",
                newName: "override_cost_adjustments");

            migrationBuilder.RenameTable(
                name: "OperationalAlerts",
                newName: "operational_alerts");

            migrationBuilder.RenameTable(
                name: "OnboardingQuestions",
                newName: "onboarding_questions");

            migrationBuilder.RenameTable(
                name: "OnboardingAnswerOptions",
                newName: "onboarding_answer_options");

            migrationBuilder.RenameTable(
                name: "OnboardingAnswerOptionConditions",
                newName: "onboarding_answer_option_conditions");

            migrationBuilder.RenameTable(
                name: "LeadCommunicationLogs",
                newName: "lead_communication_logs");

            migrationBuilder.RenameTable(
                name: "LeadActivities",
                newName: "lead_activities");

            migrationBuilder.RenameTable(
                name: "InvoiceLineItems",
                newName: "invoice_line_items");

            migrationBuilder.RenameTable(
                name: "GatewayPriceMappings",
                newName: "gateway_price_mappings");

            migrationBuilder.RenameTable(
                name: "EditionVersions",
                newName: "edition_versions");

            migrationBuilder.RenameTable(
                name: "EditionPromotions",
                newName: "edition_promotions");

            migrationBuilder.RenameTable(
                name: "EditionPrices",
                newName: "edition_prices");

            migrationBuilder.RenameTable(
                name: "EditionFeatures",
                newName: "edition_features");

            migrationBuilder.RenameTable(
                name: "EditionCategories",
                newName: "edition_categories");

            migrationBuilder.RenameTable(
                name: "ConnectPlatformSettings",
                newName: "connect_platform_settings");

            migrationBuilder.RenameTable(
                name: "CommissionLedgerEntries",
                newName: "commission_ledger_entries");

            migrationBuilder.RenameTable(
                name: "CommissionInvoices",
                newName: "commission_invoices");

            migrationBuilder.RenameTable(
                name: "CommissionChargeAttempts",
                newName: "commission_charge_attempts");

            migrationBuilder.RenameTable(
                name: "AnalyticsSnapshots",
                newName: "analytics_snapshots");

            migrationBuilder.RenameTable(
                name: "AnalyticsReportPreferences",
                newName: "analytics_report_preferences");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_tenant_id",
                table: "invoices",
                newName: "IX_invoices_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_subscription_id",
                table: "invoices",
                newName: "IX_invoices_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_stripe_invoice_id",
                table: "invoices",
                newName: "IX_invoices_stripe_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_status",
                table: "invoices",
                newName: "IX_invoices_status");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_is_deleted",
                table: "invoices",
                newName: "IX_invoices_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_Invoices_invoice_number",
                table: "invoices",
                newName: "IX_invoices_invoice_number");

            migrationBuilder.RenameIndex(
                name: "IX_Features_name",
                table: "features",
                newName: "IX_features_name");

            migrationBuilder.RenameIndex(
                name: "IX_Features_module",
                table: "features",
                newName: "IX_features_module");

            migrationBuilder.RenameIndex(
                name: "IX_Features_is_deleted",
                table: "features",
                newName: "IX_features_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_Features_category",
                table: "features",
                newName: "IX_features_category");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_name",
                table: "editions",
                newName: "IX_editions_name");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_is_retired",
                table: "editions",
                newName: "IX_editions_is_retired");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_is_deleted",
                table: "editions",
                newName: "IX_editions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_fallback_edition_id",
                table: "editions",
                newName: "IX_editions_fallback_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_edition_category_id",
                table: "editions",
                newName: "IX_editions_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_Editions_created_by_tenant_id",
                table: "editions",
                newName: "IX_editions_created_by_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_user_id_tenant_id_status",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_user_id_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_user_id",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_user_id");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_trial_ends_at",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_trial_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_tenant_plan_id",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_tenant_id",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_status",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_status");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_promotion_id",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_promotion_id");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_is_deleted",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_UserSubscriptions_expires_at",
                table: "user_subscriptions",
                newName: "IX_user_subscriptions_expires_at");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_tenant_id",
                table: "trial_notifications",
                newName: "IX_trial_notifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_subscription_id_stage",
                table: "trial_notifications",
                newName: "IX_trial_notifications_subscription_id_stage");

            migrationBuilder.RenameIndex(
                name: "IX_TrialNotifications_is_deleted",
                table: "trial_notifications",
                newName: "IX_trial_notifications_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_trial_ends_at",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_trial_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_tenant_id_type_status",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_tenant_id_type_status");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_tenant_id",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_is_deleted",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_grace_period_ends_at",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_grace_period_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_gateway_subscription_id",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_gateway_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_edition_id",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_downgraded_from_edition_id",
                table: "tenant_subscriptions",
                newName: "IX_tenant_subscriptions_downgraded_from_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_tenant_id",
                table: "tenant_stripe_accounts",
                newName: "IX_tenant_stripe_accounts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_stripe_account_id",
                table: "tenant_stripe_accounts",
                newName: "IX_tenant_stripe_accounts_stripe_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_onboarding_status",
                table: "tenant_stripe_accounts",
                newName: "IX_tenant_stripe_accounts_onboarding_status");

            migrationBuilder.RenameIndex(
                name: "IX_TenantStripeAccounts_is_deleted",
                table: "tenant_stripe_accounts",
                newName: "IX_tenant_stripe_accounts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_tenant_plan_id_version_number",
                table: "tenant_plan_versions",
                newName: "IX_tenant_plan_versions_tenant_plan_id_version_number");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_tenant_plan_id",
                table: "tenant_plan_versions",
                newName: "IX_tenant_plan_versions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_status",
                table: "tenant_plan_versions",
                newName: "IX_tenant_plan_versions_status");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanVersions_is_deleted",
                table: "tenant_plan_versions",
                newName: "IX_tenant_plan_versions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_tenant_id_sort_order",
                table: "tenant_plans",
                newName: "IX_tenant_plans_tenant_id_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_tenant_id_name",
                table: "tenant_plans",
                newName: "IX_tenant_plans_tenant_id_name");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_tenant_id",
                table: "tenant_plans",
                newName: "IX_tenant_plans_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_status",
                table: "tenant_plans",
                newName: "IX_tenant_plans_status");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_is_public",
                table: "tenant_plans",
                newName: "IX_tenant_plans_is_public");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_is_deleted",
                table: "tenant_plans",
                newName: "IX_tenant_plans_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_is_active",
                table: "tenant_plans",
                newName: "IX_tenant_plans_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlans_fallback_plan_id",
                table: "tenant_plans",
                newName: "IX_tenant_plans_fallback_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_tenant_plan_id",
                table: "tenant_plan_promotions",
                newName: "IX_tenant_plan_promotions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_tenant_id_code",
                table: "tenant_plan_promotions",
                newName: "IX_tenant_plan_promotions_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_tenant_id",
                table: "tenant_plan_promotions",
                newName: "IX_tenant_plan_promotions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPromotions_is_deleted",
                table: "tenant_plan_promotions",
                newName: "IX_tenant_plan_promotions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPrices_tenant_plan_id_currency_billing_cycle",
                table: "tenant_plan_prices",
                newName: "IX_tenant_plan_prices_tenant_plan_id_currency_billing_cycle");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanPrices_tenant_plan_id",
                table: "tenant_plan_prices",
                newName: "IX_tenant_plan_prices_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_tenant_feature_definition~",
                table: "tenant_plan_features",
                newName: "IX_tenant_plan_features_tenant_plan_id_tenant_feature_definiti~");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id",
                table: "tenant_plan_features",
                newName: "IX_tenant_plan_features_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPlanFeatures_tenant_feature_definition_id",
                table: "tenant_plan_features",
                newName: "IX_tenant_plan_features_tenant_feature_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantPaymentGateways_tenant_id_gateway",
                table: "tenant_payment_gateways",
                newName: "IX_tenant_payment_gateways_tenant_id_gateway");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_tenant_id_feature_id",
                table: "tenant_feature_overrides",
                newName: "IX_tenant_feature_overrides_tenant_id_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_tenant_id",
                table: "tenant_feature_overrides",
                newName: "IX_tenant_feature_overrides_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_is_deleted",
                table: "tenant_feature_overrides",
                newName: "IX_tenant_feature_overrides_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureOverrides_feature_id",
                table: "tenant_feature_overrides",
                newName: "IX_tenant_feature_overrides_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_tenant_id_key",
                table: "tenant_feature_definitions",
                newName: "IX_tenant_feature_definitions_tenant_id_key");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_tenant_id",
                table: "tenant_feature_definitions",
                newName: "IX_tenant_feature_definitions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantFeatureDefinitions_is_deleted",
                table: "tenant_feature_definitions",
                newName: "IX_tenant_feature_definitions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_stripe_event_id",
                table: "stripe_event_logs",
                newName: "IX_stripe_event_logs_stripe_event_id");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_status_processed_at",
                table: "stripe_event_logs",
                newName: "IX_stripe_event_logs_status_processed_at");

            migrationBuilder.RenameIndex(
                name: "IX_StripeEventLogs_is_deleted",
                table: "stripe_event_logs",
                newName: "IX_stripe_event_logs_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_SignupWelcomeContents_key",
                table: "signup_welcome_contents",
                newName: "IX_signup_welcome_contents_key");

            migrationBuilder.RenameIndex(
                name: "IX_SignupWelcomeContents_is_deleted",
                table: "signup_welcome_contents",
                newName: "IX_signup_welcome_contents_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_sort_order",
                table: "signup_trust_marks",
                newName: "IX_signup_trust_marks_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_key",
                table: "signup_trust_marks",
                newName: "IX_signup_trust_marks_key");

            migrationBuilder.RenameIndex(
                name: "IX_SignupTrustMarks_is_deleted",
                table: "signup_trust_marks",
                newName: "IX_signup_trust_marks_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_signup_session_ref_question_key",
                table: "signup_session_answers",
                newName: "IX_signup_session_answers_signup_session_ref_question_key");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_signup_session_ref",
                table: "signup_session_answers",
                newName: "IX_signup_session_answers_signup_session_ref");

            migrationBuilder.RenameIndex(
                name: "IX_SignupSessionAnswers_is_deleted",
                table: "signup_session_answers",
                newName: "IX_signup_session_answers_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_sort_order",
                table: "signup_customer_logos",
                newName: "IX_signup_customer_logos_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_key",
                table: "signup_customer_logos",
                newName: "IX_signup_customer_logos_key");

            migrationBuilder.RenameIndex(
                name: "IX_SignupCustomerLogos_is_deleted",
                table: "signup_customer_logos",
                newName: "IX_signup_customer_logos_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_SignupContentSettings_key",
                table: "signup_content_settings",
                newName: "IX_signup_content_settings_key");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_tenant_id",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_subscription_id_billing_period_end~",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_subscription_id_billing_period_e~");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_is_deleted",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_idempotency_key",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_gateway_transaction_id",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_gateway_status_charge_started_at",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_gateway_status_charge_started_at");

            migrationBuilder.RenameIndex(
                name: "IX_RecurringBillingAttempts_gateway_order_id",
                table: "recurring_billing_attempts",
                newName: "IX_recurring_billing_attempts_gateway_order_id");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_recommended_edition_id",
                table: "recommendation_rules",
                newName: "IX_recommendation_rules_recommended_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_priority",
                table: "recommendation_rules",
                newName: "IX_recommendation_rules_priority");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_is_deleted",
                table: "recommendation_rules",
                newName: "IX_recommendation_rules_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_RecommendationRules_edition_category_id",
                table: "recommendation_rules",
                newName: "IX_recommendation_rules_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_tenant_id_resource_type",
                table: "quota_counters",
                newName: "IX_quota_counters_tenant_id_resource_type");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_tenant_id",
                table: "quota_counters",
                newName: "IX_quota_counters_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id_resource_type_is_deleted",
                table: "quota_counters",
                newName: "IX_quota_counters_pool_root_tenant_id_resource_type_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id",
                table: "quota_counters",
                newName: "IX_quota_counters_pool_root_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_QuotaCounters_is_deleted",
                table: "quota_counters",
                newName: "IX_quota_counters_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_tenant_id",
                table: "promotion_redemptions",
                newName: "IX_promotion_redemptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_redeemed_at",
                table: "promotion_redemptions",
                newName: "IX_promotion_redemptions_redeemed_at");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_promotion_id_email_hash",
                table: "promotion_redemptions",
                newName: "IX_promotion_redemptions_promotion_id_email_hash");

            migrationBuilder.RenameIndex(
                name: "IX_PromotionRedemptions_promotion_id",
                table: "promotion_redemptions",
                newName: "IX_promotion_redemptions_promotion_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_status",
                table: "platform_leads",
                newName: "IX_platform_leads_status");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_requested_at",
                table: "platform_leads",
                newName: "IX_platform_leads_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_parent_lead_id",
                table: "platform_leads",
                newName: "IX_platform_leads_parent_lead_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_email_company_name_requested_at",
                table: "platform_leads",
                newName: "IX_platform_leads_email_company_name_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformLeads_email",
                table: "platform_leads",
                newName: "IX_platform_leads_email");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_user_subscription_id",
                table: "platform_commissions",
                newName: "IX_platform_commissions_user_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_tenant_stripe_account_id",
                table: "platform_commissions",
                newName: "IX_platform_commissions_tenant_stripe_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_tenant_id_created_at",
                table: "platform_commissions",
                newName: "IX_platform_commissions_tenant_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_tenant_id",
                table: "platform_commissions",
                newName: "IX_platform_commissions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_stripe_payment_intent_id",
                table: "platform_commissions",
                newName: "IX_platform_commissions_stripe_payment_intent_id");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_status",
                table: "platform_commissions",
                newName: "IX_platform_commissions_status");

            migrationBuilder.RenameIndex(
                name: "IX_PlatformCommissions_is_deleted",
                table: "platform_commissions",
                newName: "IX_platform_commissions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_status_modified_at_created_at",
                table: "pending_signup_sessions",
                newName: "IX_pending_signup_sessions_status_modified_at_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_status_expires_at_is_deleted",
                table: "pending_signup_sessions",
                newName: "IX_pending_signup_sessions_status_expires_at_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_session_id",
                table: "pending_signup_sessions",
                newName: "IX_pending_signup_sessions_session_id");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_is_deleted",
                table: "pending_signup_sessions",
                newName: "IX_pending_signup_sessions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PendingSignupSessions_contact_email",
                table: "pending_signup_sessions",
                newName: "IX_pending_signup_sessions_contact_email");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_status_processed_at",
                table: "paymob_event_logs",
                newName: "IX_paymob_event_logs_status_processed_at");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_paymob_event_id",
                table: "paymob_event_logs",
                newName: "IX_paymob_event_logs_paymob_event_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymobEventLogs_is_deleted",
                table: "paymob_event_logs",
                newName: "IX_paymob_event_logs_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_tenant_id",
                table: "payment_transactions",
                newName: "IX_payment_transactions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_status",
                table: "payment_transactions",
                newName: "IX_payment_transactions_status");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_is_deleted",
                table: "payment_transactions",
                newName: "IX_payment_transactions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_invoice_id",
                table: "payment_transactions",
                newName: "IX_payment_transactions_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_PaymentTransactions_gateway_transaction_id",
                table: "payment_transactions",
                newName: "IX_payment_transactions_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_OverrideCostAdjustments_override_id",
                table: "override_cost_adjustments",
                newName: "IX_override_cost_adjustments_override_id");

            migrationBuilder.RenameIndex(
                name: "IX_OverrideCostAdjustments_is_deleted",
                table: "override_cost_adjustments",
                newName: "IX_override_cost_adjustments_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_type",
                table: "operational_alerts",
                newName: "IX_operational_alerts_type");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_status",
                table: "operational_alerts",
                newName: "IX_operational_alerts_status");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_severity",
                table: "operational_alerts",
                newName: "IX_operational_alerts_severity");

            migrationBuilder.RenameIndex(
                name: "IX_OperationalAlerts_created_at",
                table: "operational_alerts",
                newName: "IX_operational_alerts_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_sort_order",
                table: "onboarding_questions",
                newName: "IX_onboarding_questions_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_key",
                table: "onboarding_questions",
                newName: "IX_onboarding_questions_key");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_is_deleted",
                table: "onboarding_questions",
                newName: "IX_onboarding_questions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingQuestions_edition_category_id",
                table: "onboarding_questions",
                newName: "IX_onboarding_questions_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_sort_order",
                table: "onboarding_answer_options",
                newName: "IX_onboarding_answer_options_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_onboarding_question_id_value",
                table: "onboarding_answer_options",
                newName: "IX_onboarding_answer_options_onboarding_question_id_value");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptions_is_deleted",
                table: "onboarding_answer_options",
                newName: "IX_onboarding_answer_options_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_is_deleted",
                table: "onboarding_answer_option_conditions",
                newName: "IX_onboarding_answer_option_conditions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_depends_on_question_key",
                table: "onboarding_answer_option_conditions",
                newName: "IX_onboarding_answer_option_conditions_depends_on_question_key");

            migrationBuilder.RenameIndex(
                name: "IX_OnboardingAnswerOptionConditions_answer_option_id",
                table: "onboarding_answer_option_conditions",
                newName: "IX_onboarding_answer_option_conditions_answer_option_id");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_sent_by_admin_id",
                table: "lead_communication_logs",
                newName: "IX_lead_communication_logs_sent_by_admin_id");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_sent_at",
                table: "lead_communication_logs",
                newName: "IX_lead_communication_logs_sent_at");

            migrationBuilder.RenameIndex(
                name: "IX_LeadCommunicationLogs_lead_id",
                table: "lead_communication_logs",
                newName: "IX_lead_communication_logs_lead_id");

            migrationBuilder.RenameIndex(
                name: "IX_LeadActivities_lead_id_occurred_at",
                table: "lead_activities",
                newName: "IX_lead_activities_lead_id_occurred_at");

            migrationBuilder.RenameIndex(
                name: "IX_InvoiceLineItems_is_deleted",
                table: "invoice_line_items",
                newName: "IX_invoice_line_items_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_InvoiceLineItems_invoice_id",
                table: "invoice_line_items",
                newName: "IX_invoice_line_items_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_gateway_product_id",
                table: "gateway_price_mappings",
                newName: "IX_gateway_price_mappings_gateway_product_id");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_gateway_plan_id",
                table: "gateway_price_mappings",
                newName: "IX_gateway_price_mappings_gateway_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_GatewayPriceMappings_edition_price_id_gateway",
                table: "gateway_price_mappings",
                newName: "IX_gateway_price_mappings_edition_price_id_gateway");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_status",
                table: "edition_versions",
                newName: "IX_edition_versions_status");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_is_deleted",
                table: "edition_versions",
                newName: "IX_edition_versions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_EditionVersions_edition_id_version_number",
                table: "edition_versions",
                newName: "IX_edition_versions_edition_id_version_number");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_sync_status",
                table: "edition_promotions",
                newName: "IX_edition_promotions_sync_status");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_stripe_coupon_id",
                table: "edition_promotions",
                newName: "IX_edition_promotions_stripe_coupon_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_is_deleted",
                table: "edition_promotions",
                newName: "IX_edition_promotions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_is_active",
                table: "edition_promotions",
                newName: "IX_edition_promotions_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "edition_promotions",
                newName: "IX_edition_promotions_edition_id_promo_code");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPromotions_edition_id",
                table: "edition_promotions",
                newName: "IX_edition_promotions_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_is_deleted",
                table: "edition_prices",
                newName: "IX_edition_prices_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_edition_id_currency_billing_cycle",
                table: "edition_prices",
                newName: "IX_edition_prices_edition_id_currency_billing_cycle");

            migrationBuilder.RenameIndex(
                name: "IX_EditionPrices_edition_id",
                table: "edition_prices",
                newName: "IX_edition_prices_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_is_deleted",
                table: "edition_features",
                newName: "IX_edition_features_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_feature_id",
                table: "edition_features",
                newName: "IX_edition_features_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_edition_id_feature_id",
                table: "edition_features",
                newName: "IX_edition_features_edition_id_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionFeatures_edition_id",
                table: "edition_features",
                newName: "IX_edition_features_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_sort_order",
                table: "edition_categories",
                newName: "IX_edition_categories_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_name",
                table: "edition_categories",
                newName: "IX_edition_categories_name");

            migrationBuilder.RenameIndex(
                name: "IX_EditionCategories_is_deleted",
                table: "edition_categories",
                newName: "IX_edition_categories_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_ConnectPlatformSettings_is_deleted",
                table: "connect_platform_settings",
                newName: "IX_connect_platform_settings_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_tenant_id_status",
                table: "commission_ledger_entries",
                newName: "IX_commission_ledger_entries_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_status",
                table: "commission_ledger_entries",
                newName: "IX_commission_ledger_entries_status");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_gateway_transaction_id",
                table: "commission_ledger_entries",
                newName: "IX_commission_ledger_entries_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id",
                table: "commission_ledger_entries",
                newName: "IX_commission_ledger_entries_commission_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_tenant_id_status",
                table: "commission_invoices",
                newName: "IX_commission_invoices_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_status_next_retry_at",
                table: "commission_invoices",
                newName: "IX_commission_invoices_status_next_retry_at");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionInvoices_invoice_number",
                table: "commission_invoices",
                newName: "IX_commission_invoices_invoice_number");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_tenant_id",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_status_charge_started_at",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_status_charge_started_at");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_is_deleted",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_idempotency_key",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_gateway_transaction_id",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_gateway_order_id",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_gateway_order_id");

            migrationBuilder.RenameIndex(
                name: "IX_CommissionChargeAttempts_commission_invoice_id_sequence",
                table: "commission_charge_attempts",
                newName: "IX_commission_charge_attempts_commission_invoice_id_sequence");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_tenant_id_month",
                table: "analytics_snapshots",
                newName: "IX_analytics_snapshots_tenant_id_month");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_tenant_id",
                table: "analytics_snapshots",
                newName: "IX_analytics_snapshots_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_month",
                table: "analytics_snapshots",
                newName: "IX_analytics_snapshots_month");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_is_deleted",
                table: "analytics_snapshots",
                newName: "IX_analytics_snapshots_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsSnapshots_health_score",
                table: "analytics_snapshots",
                newName: "IX_analytics_snapshots_health_score");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_is_deleted",
                table: "analytics_report_preferences",
                newName: "IX_analytics_report_preferences_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_cadence",
                table: "analytics_report_preferences",
                newName: "IX_analytics_report_preferences_cadence");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsReportPreferences_admin_id",
                table: "analytics_report_preferences",
                newName: "IX_analytics_report_preferences_admin_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_invoices",
                table: "invoices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_features",
                table: "features",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_editions",
                table: "editions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_user_subscriptions",
                table: "user_subscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_trial_notifications",
                table: "trial_notifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_subscriptions",
                table: "tenant_subscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_stripe_accounts",
                table: "tenant_stripe_accounts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_plan_versions",
                table: "tenant_plan_versions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_plans",
                table: "tenant_plans",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_plan_promotions",
                table: "tenant_plan_promotions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_plan_prices",
                table: "tenant_plan_prices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_plan_features",
                table: "tenant_plan_features",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_payment_gateways",
                table: "tenant_payment_gateways",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_feature_overrides",
                table: "tenant_feature_overrides",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_tenant_feature_definitions",
                table: "tenant_feature_definitions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_stripe_event_logs",
                table: "stripe_event_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_signup_welcome_contents",
                table: "signup_welcome_contents",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_signup_trust_marks",
                table: "signup_trust_marks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_signup_session_answers",
                table: "signup_session_answers",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_signup_customer_logos",
                table: "signup_customer_logos",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_signup_content_settings",
                table: "signup_content_settings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_recurring_billing_attempts",
                table: "recurring_billing_attempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_recommendation_rules",
                table: "recommendation_rules",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_quota_counters",
                table: "quota_counters",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_promotion_redemptions",
                table: "promotion_redemptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_platform_leads",
                table: "platform_leads",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_platform_commissions",
                table: "platform_commissions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_pending_signup_sessions",
                table: "pending_signup_sessions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_paymob_event_logs",
                table: "paymob_event_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_payment_transactions",
                table: "payment_transactions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_override_cost_adjustments",
                table: "override_cost_adjustments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_operational_alerts",
                table: "operational_alerts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_onboarding_questions",
                table: "onboarding_questions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_onboarding_answer_options",
                table: "onboarding_answer_options",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_onboarding_answer_option_conditions",
                table: "onboarding_answer_option_conditions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_lead_communication_logs",
                table: "lead_communication_logs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_lead_activities",
                table: "lead_activities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_invoice_line_items",
                table: "invoice_line_items",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_gateway_price_mappings",
                table: "gateway_price_mappings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_edition_versions",
                table: "edition_versions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_edition_promotions",
                table: "edition_promotions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_edition_prices",
                table: "edition_prices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_edition_features",
                table: "edition_features",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_edition_categories",
                table: "edition_categories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_connect_platform_settings",
                table: "connect_platform_settings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_commission_ledger_entries",
                table: "commission_ledger_entries",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_commission_invoices",
                table: "commission_invoices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_commission_charge_attempts",
                table: "commission_charge_attempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_analytics_snapshots",
                table: "analytics_snapshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_analytics_report_preferences",
                table: "analytics_report_preferences",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_commission_charge_attempts_commission_invoices_commission_i~",
                table: "commission_charge_attempts",
                column: "commission_invoice_id",
                principalTable: "commission_invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_commission_ledger_entries_commission_invoices_commission_in~",
                table: "commission_ledger_entries",
                column: "commission_invoice_id",
                principalTable: "commission_invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_edition_features_editions_edition_id",
                table: "edition_features",
                column: "edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_edition_features_features_feature_id",
                table: "edition_features",
                column: "feature_id",
                principalTable: "features",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_edition_prices_editions_edition_id",
                table: "edition_prices",
                column: "edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_edition_promotions_editions_edition_id",
                table: "edition_promotions",
                column: "edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_edition_versions_editions_edition_id",
                table: "edition_versions",
                column: "edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_editions_edition_categories_edition_category_id",
                table: "editions",
                column: "edition_category_id",
                principalTable: "edition_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_editions_editions_fallback_edition_id",
                table: "editions",
                column: "fallback_edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_gateway_price_mappings_edition_prices_edition_price_id",
                table: "gateway_price_mappings",
                column: "edition_price_id",
                principalTable: "edition_prices",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_invoice_line_items_invoices_invoice_id",
                table: "invoice_line_items",
                column: "invoice_id",
                principalTable: "invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_invoices_tenant_subscriptions_subscription_id",
                table: "invoices",
                column: "subscription_id",
                principalTable: "tenant_subscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_lead_activities_platform_leads_lead_id",
                table: "lead_activities",
                column: "lead_id",
                principalTable: "platform_leads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_lead_communication_logs_platform_leads_lead_id",
                table: "lead_communication_logs",
                column: "lead_id",
                principalTable: "platform_leads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_onboarding_answer_option_conditions_onboarding_answer_optio~",
                table: "onboarding_answer_option_conditions",
                column: "answer_option_id",
                principalTable: "onboarding_answer_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_onboarding_answer_options_onboarding_questions_onboarding_q~",
                table: "onboarding_answer_options",
                column: "onboarding_question_id",
                principalTable: "onboarding_questions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_onboarding_questions_edition_categories_edition_category_id",
                table: "onboarding_questions",
                column: "edition_category_id",
                principalTable: "edition_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_override_cost_adjustments_tenant_feature_overrides_override~",
                table: "override_cost_adjustments",
                column: "override_id",
                principalTable: "tenant_feature_overrides",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_payment_transactions_invoices_invoice_id",
                table: "payment_transactions",
                column: "invoice_id",
                principalTable: "invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_platform_commissions_tenant_stripe_accounts_tenant_stripe_a~",
                table: "platform_commissions",
                column: "tenant_stripe_account_id",
                principalTable: "tenant_stripe_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_platform_commissions_user_subscriptions_user_subscription_id",
                table: "platform_commissions",
                column: "user_subscription_id",
                principalTable: "user_subscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_platform_leads_platform_leads_parent_lead_id",
                table: "platform_leads",
                column: "parent_lead_id",
                principalTable: "platform_leads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_promotion_redemptions_edition_promotions_promotion_id",
                table: "promotion_redemptions",
                column: "promotion_id",
                principalTable: "edition_promotions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_recommendation_rules_edition_categories_edition_category_id",
                table: "recommendation_rules",
                column: "edition_category_id",
                principalTable: "edition_categories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_recommendation_rules_editions_recommended_edition_id",
                table: "recommendation_rules",
                column: "recommended_edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_feature_overrides_features_feature_id",
                table: "tenant_feature_overrides",
                column: "feature_id",
                principalTable: "features",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plan_features_tenant_feature_definitions_tenant_feat~",
                table: "tenant_plan_features",
                column: "tenant_feature_definition_id",
                principalTable: "tenant_feature_definitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plan_features_tenant_plans_tenant_plan_id",
                table: "tenant_plan_features",
                column: "tenant_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plan_prices_tenant_plans_tenant_plan_id",
                table: "tenant_plan_prices",
                column: "tenant_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plan_promotions_tenant_plans_tenant_plan_id",
                table: "tenant_plan_promotions",
                column: "tenant_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plan_versions_tenant_plans_tenant_plan_id",
                table: "tenant_plan_versions",
                column: "tenant_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_plans_tenant_plans_fallback_plan_id",
                table: "tenant_plans",
                column: "fallback_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_subscriptions_editions_downgraded_from_edition_id",
                table: "tenant_subscriptions",
                column: "downgraded_from_edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_subscriptions_editions_edition_id",
                table: "tenant_subscriptions",
                column: "edition_id",
                principalTable: "editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_trial_snapshots_tenant_subscriptions_subscription_id",
                table: "trial_snapshots",
                column: "subscription_id",
                principalTable: "tenant_subscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_user_subscriptions_tenant_plan_promotions_promotion_id",
                table: "user_subscriptions",
                column: "promotion_id",
                principalTable: "tenant_plan_promotions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_user_subscriptions_tenant_plans_tenant_plan_id",
                table: "user_subscriptions",
                column: "tenant_plan_id",
                principalTable: "tenant_plans",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_commission_charge_attempts_commission_invoices_commission_i~",
                table: "commission_charge_attempts");

            migrationBuilder.DropForeignKey(
                name: "FK_commission_ledger_entries_commission_invoices_commission_in~",
                table: "commission_ledger_entries");

            migrationBuilder.DropForeignKey(
                name: "FK_edition_features_editions_edition_id",
                table: "edition_features");

            migrationBuilder.DropForeignKey(
                name: "FK_edition_features_features_feature_id",
                table: "edition_features");

            migrationBuilder.DropForeignKey(
                name: "FK_edition_prices_editions_edition_id",
                table: "edition_prices");

            migrationBuilder.DropForeignKey(
                name: "FK_edition_promotions_editions_edition_id",
                table: "edition_promotions");

            migrationBuilder.DropForeignKey(
                name: "FK_edition_versions_editions_edition_id",
                table: "edition_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_editions_edition_categories_edition_category_id",
                table: "editions");

            migrationBuilder.DropForeignKey(
                name: "FK_editions_editions_fallback_edition_id",
                table: "editions");

            migrationBuilder.DropForeignKey(
                name: "FK_gateway_price_mappings_edition_prices_edition_price_id",
                table: "gateway_price_mappings");

            migrationBuilder.DropForeignKey(
                name: "FK_invoice_line_items_invoices_invoice_id",
                table: "invoice_line_items");

            migrationBuilder.DropForeignKey(
                name: "FK_invoices_tenant_subscriptions_subscription_id",
                table: "invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_lead_activities_platform_leads_lead_id",
                table: "lead_activities");

            migrationBuilder.DropForeignKey(
                name: "FK_lead_communication_logs_platform_leads_lead_id",
                table: "lead_communication_logs");

            migrationBuilder.DropForeignKey(
                name: "FK_onboarding_answer_option_conditions_onboarding_answer_optio~",
                table: "onboarding_answer_option_conditions");

            migrationBuilder.DropForeignKey(
                name: "FK_onboarding_answer_options_onboarding_questions_onboarding_q~",
                table: "onboarding_answer_options");

            migrationBuilder.DropForeignKey(
                name: "FK_onboarding_questions_edition_categories_edition_category_id",
                table: "onboarding_questions");

            migrationBuilder.DropForeignKey(
                name: "FK_override_cost_adjustments_tenant_feature_overrides_override~",
                table: "override_cost_adjustments");

            migrationBuilder.DropForeignKey(
                name: "FK_payment_transactions_invoices_invoice_id",
                table: "payment_transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_platform_commissions_tenant_stripe_accounts_tenant_stripe_a~",
                table: "platform_commissions");

            migrationBuilder.DropForeignKey(
                name: "FK_platform_commissions_user_subscriptions_user_subscription_id",
                table: "platform_commissions");

            migrationBuilder.DropForeignKey(
                name: "FK_platform_leads_platform_leads_parent_lead_id",
                table: "platform_leads");

            migrationBuilder.DropForeignKey(
                name: "FK_promotion_redemptions_edition_promotions_promotion_id",
                table: "promotion_redemptions");

            migrationBuilder.DropForeignKey(
                name: "FK_recommendation_rules_edition_categories_edition_category_id",
                table: "recommendation_rules");

            migrationBuilder.DropForeignKey(
                name: "FK_recommendation_rules_editions_recommended_edition_id",
                table: "recommendation_rules");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_feature_overrides_features_feature_id",
                table: "tenant_feature_overrides");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plan_features_tenant_feature_definitions_tenant_feat~",
                table: "tenant_plan_features");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plan_features_tenant_plans_tenant_plan_id",
                table: "tenant_plan_features");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plan_prices_tenant_plans_tenant_plan_id",
                table: "tenant_plan_prices");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plan_promotions_tenant_plans_tenant_plan_id",
                table: "tenant_plan_promotions");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plan_versions_tenant_plans_tenant_plan_id",
                table: "tenant_plan_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_plans_tenant_plans_fallback_plan_id",
                table: "tenant_plans");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_subscriptions_editions_downgraded_from_edition_id",
                table: "tenant_subscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_tenant_subscriptions_editions_edition_id",
                table: "tenant_subscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_trial_snapshots_tenant_subscriptions_subscription_id",
                table: "trial_snapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_user_subscriptions_tenant_plan_promotions_promotion_id",
                table: "user_subscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_user_subscriptions_tenant_plans_tenant_plan_id",
                table: "user_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_invoices",
                table: "invoices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_features",
                table: "features");

            migrationBuilder.DropPrimaryKey(
                name: "PK_editions",
                table: "editions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_user_subscriptions",
                table: "user_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_trial_notifications",
                table: "trial_notifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_subscriptions",
                table: "tenant_subscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_stripe_accounts",
                table: "tenant_stripe_accounts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_plans",
                table: "tenant_plans");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_plan_versions",
                table: "tenant_plan_versions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_plan_promotions",
                table: "tenant_plan_promotions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_plan_prices",
                table: "tenant_plan_prices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_plan_features",
                table: "tenant_plan_features");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_payment_gateways",
                table: "tenant_payment_gateways");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_feature_overrides",
                table: "tenant_feature_overrides");

            migrationBuilder.DropPrimaryKey(
                name: "PK_tenant_feature_definitions",
                table: "tenant_feature_definitions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_stripe_event_logs",
                table: "stripe_event_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_signup_welcome_contents",
                table: "signup_welcome_contents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_signup_trust_marks",
                table: "signup_trust_marks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_signup_session_answers",
                table: "signup_session_answers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_signup_customer_logos",
                table: "signup_customer_logos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_signup_content_settings",
                table: "signup_content_settings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_recurring_billing_attempts",
                table: "recurring_billing_attempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_recommendation_rules",
                table: "recommendation_rules");

            migrationBuilder.DropPrimaryKey(
                name: "PK_quota_counters",
                table: "quota_counters");

            migrationBuilder.DropPrimaryKey(
                name: "PK_promotion_redemptions",
                table: "promotion_redemptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_platform_leads",
                table: "platform_leads");

            migrationBuilder.DropPrimaryKey(
                name: "PK_platform_commissions",
                table: "platform_commissions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_pending_signup_sessions",
                table: "pending_signup_sessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_paymob_event_logs",
                table: "paymob_event_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_payment_transactions",
                table: "payment_transactions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_override_cost_adjustments",
                table: "override_cost_adjustments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_operational_alerts",
                table: "operational_alerts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_onboarding_questions",
                table: "onboarding_questions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_onboarding_answer_options",
                table: "onboarding_answer_options");

            migrationBuilder.DropPrimaryKey(
                name: "PK_onboarding_answer_option_conditions",
                table: "onboarding_answer_option_conditions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_lead_communication_logs",
                table: "lead_communication_logs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_lead_activities",
                table: "lead_activities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_invoice_line_items",
                table: "invoice_line_items");

            migrationBuilder.DropPrimaryKey(
                name: "PK_gateway_price_mappings",
                table: "gateway_price_mappings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_edition_versions",
                table: "edition_versions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_edition_promotions",
                table: "edition_promotions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_edition_prices",
                table: "edition_prices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_edition_features",
                table: "edition_features");

            migrationBuilder.DropPrimaryKey(
                name: "PK_edition_categories",
                table: "edition_categories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_connect_platform_settings",
                table: "connect_platform_settings");

            migrationBuilder.DropPrimaryKey(
                name: "PK_commission_ledger_entries",
                table: "commission_ledger_entries");

            migrationBuilder.DropPrimaryKey(
                name: "PK_commission_invoices",
                table: "commission_invoices");

            migrationBuilder.DropPrimaryKey(
                name: "PK_commission_charge_attempts",
                table: "commission_charge_attempts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_analytics_snapshots",
                table: "analytics_snapshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_analytics_report_preferences",
                table: "analytics_report_preferences");

            migrationBuilder.RenameTable(
                name: "invoices",
                newName: "Invoices");

            migrationBuilder.RenameTable(
                name: "features",
                newName: "Features");

            migrationBuilder.RenameTable(
                name: "editions",
                newName: "Editions");

            migrationBuilder.RenameTable(
                name: "user_subscriptions",
                newName: "UserSubscriptions");

            migrationBuilder.RenameTable(
                name: "trial_notifications",
                newName: "TrialNotifications");

            migrationBuilder.RenameTable(
                name: "tenant_subscriptions",
                newName: "TenantSubscriptions");

            migrationBuilder.RenameTable(
                name: "tenant_stripe_accounts",
                newName: "TenantStripeAccounts");

            migrationBuilder.RenameTable(
                name: "tenant_plans",
                newName: "TenantPlans");

            migrationBuilder.RenameTable(
                name: "tenant_plan_versions",
                newName: "TenantPlanVersions");

            migrationBuilder.RenameTable(
                name: "tenant_plan_promotions",
                newName: "TenantPlanPromotions");

            migrationBuilder.RenameTable(
                name: "tenant_plan_prices",
                newName: "TenantPlanPrices");

            migrationBuilder.RenameTable(
                name: "tenant_plan_features",
                newName: "TenantPlanFeatures");

            migrationBuilder.RenameTable(
                name: "tenant_payment_gateways",
                newName: "TenantPaymentGateways");

            migrationBuilder.RenameTable(
                name: "tenant_feature_overrides",
                newName: "TenantFeatureOverrides");

            migrationBuilder.RenameTable(
                name: "tenant_feature_definitions",
                newName: "TenantFeatureDefinitions");

            migrationBuilder.RenameTable(
                name: "stripe_event_logs",
                newName: "StripeEventLogs");

            migrationBuilder.RenameTable(
                name: "signup_welcome_contents",
                newName: "SignupWelcomeContents");

            migrationBuilder.RenameTable(
                name: "signup_trust_marks",
                newName: "SignupTrustMarks");

            migrationBuilder.RenameTable(
                name: "signup_session_answers",
                newName: "SignupSessionAnswers");

            migrationBuilder.RenameTable(
                name: "signup_customer_logos",
                newName: "SignupCustomerLogos");

            migrationBuilder.RenameTable(
                name: "signup_content_settings",
                newName: "SignupContentSettings");

            migrationBuilder.RenameTable(
                name: "recurring_billing_attempts",
                newName: "RecurringBillingAttempts");

            migrationBuilder.RenameTable(
                name: "recommendation_rules",
                newName: "RecommendationRules");

            migrationBuilder.RenameTable(
                name: "quota_counters",
                newName: "QuotaCounters");

            migrationBuilder.RenameTable(
                name: "promotion_redemptions",
                newName: "PromotionRedemptions");

            migrationBuilder.RenameTable(
                name: "platform_leads",
                newName: "PlatformLeads");

            migrationBuilder.RenameTable(
                name: "platform_commissions",
                newName: "PlatformCommissions");

            migrationBuilder.RenameTable(
                name: "pending_signup_sessions",
                newName: "PendingSignupSessions");

            migrationBuilder.RenameTable(
                name: "paymob_event_logs",
                newName: "PaymobEventLogs");

            migrationBuilder.RenameTable(
                name: "payment_transactions",
                newName: "PaymentTransactions");

            migrationBuilder.RenameTable(
                name: "override_cost_adjustments",
                newName: "OverrideCostAdjustments");

            migrationBuilder.RenameTable(
                name: "operational_alerts",
                newName: "OperationalAlerts");

            migrationBuilder.RenameTable(
                name: "onboarding_questions",
                newName: "OnboardingQuestions");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_options",
                newName: "OnboardingAnswerOptions");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_option_conditions",
                newName: "OnboardingAnswerOptionConditions");

            migrationBuilder.RenameTable(
                name: "lead_communication_logs",
                newName: "LeadCommunicationLogs");

            migrationBuilder.RenameTable(
                name: "lead_activities",
                newName: "LeadActivities");

            migrationBuilder.RenameTable(
                name: "invoice_line_items",
                newName: "InvoiceLineItems");

            migrationBuilder.RenameTable(
                name: "gateway_price_mappings",
                newName: "GatewayPriceMappings");

            migrationBuilder.RenameTable(
                name: "edition_versions",
                newName: "EditionVersions");

            migrationBuilder.RenameTable(
                name: "edition_promotions",
                newName: "EditionPromotions");

            migrationBuilder.RenameTable(
                name: "edition_prices",
                newName: "EditionPrices");

            migrationBuilder.RenameTable(
                name: "edition_features",
                newName: "EditionFeatures");

            migrationBuilder.RenameTable(
                name: "edition_categories",
                newName: "EditionCategories");

            migrationBuilder.RenameTable(
                name: "connect_platform_settings",
                newName: "ConnectPlatformSettings");

            migrationBuilder.RenameTable(
                name: "commission_ledger_entries",
                newName: "CommissionLedgerEntries");

            migrationBuilder.RenameTable(
                name: "commission_invoices",
                newName: "CommissionInvoices");

            migrationBuilder.RenameTable(
                name: "commission_charge_attempts",
                newName: "CommissionChargeAttempts");

            migrationBuilder.RenameTable(
                name: "analytics_snapshots",
                newName: "AnalyticsSnapshots");

            migrationBuilder.RenameTable(
                name: "analytics_report_preferences",
                newName: "AnalyticsReportPreferences");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_tenant_id",
                table: "Invoices",
                newName: "IX_Invoices_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_subscription_id",
                table: "Invoices",
                newName: "IX_Invoices_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_stripe_invoice_id",
                table: "Invoices",
                newName: "IX_Invoices_stripe_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_status",
                table: "Invoices",
                newName: "IX_Invoices_status");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_is_deleted",
                table: "Invoices",
                newName: "IX_Invoices_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_invoices_invoice_number",
                table: "Invoices",
                newName: "IX_Invoices_invoice_number");

            migrationBuilder.RenameIndex(
                name: "IX_features_name",
                table: "Features",
                newName: "IX_Features_name");

            migrationBuilder.RenameIndex(
                name: "IX_features_module",
                table: "Features",
                newName: "IX_Features_module");

            migrationBuilder.RenameIndex(
                name: "IX_features_is_deleted",
                table: "Features",
                newName: "IX_Features_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_features_category",
                table: "Features",
                newName: "IX_Features_category");

            migrationBuilder.RenameIndex(
                name: "IX_editions_name",
                table: "Editions",
                newName: "IX_Editions_name");

            migrationBuilder.RenameIndex(
                name: "IX_editions_is_retired",
                table: "Editions",
                newName: "IX_Editions_is_retired");

            migrationBuilder.RenameIndex(
                name: "IX_editions_is_deleted",
                table: "Editions",
                newName: "IX_Editions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_editions_fallback_edition_id",
                table: "Editions",
                newName: "IX_Editions_fallback_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_editions_edition_category_id",
                table: "Editions",
                newName: "IX_Editions_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_editions_created_by_tenant_id",
                table: "Editions",
                newName: "IX_Editions_created_by_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_user_id_tenant_id_status",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_user_id_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_user_id",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_user_id");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_trial_ends_at",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_trial_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_tenant_plan_id",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_tenant_id",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_status",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_status");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_promotion_id",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_promotion_id");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_is_deleted",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_user_subscriptions_expires_at",
                table: "UserSubscriptions",
                newName: "IX_UserSubscriptions_expires_at");

            migrationBuilder.RenameIndex(
                name: "IX_trial_notifications_tenant_id",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_trial_notifications_subscription_id_stage",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_subscription_id_stage");

            migrationBuilder.RenameIndex(
                name: "IX_trial_notifications_is_deleted",
                table: "TrialNotifications",
                newName: "IX_TrialNotifications_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_trial_ends_at",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_trial_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_tenant_id_type_status",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_tenant_id_type_status");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_tenant_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_is_deleted",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_grace_period_ends_at",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_grace_period_ends_at");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_gateway_subscription_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_gateway_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_edition_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_subscriptions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_downgraded_from_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_stripe_accounts_tenant_id",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_stripe_accounts_stripe_account_id",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_stripe_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_stripe_accounts_onboarding_status",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_onboarding_status");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_stripe_accounts_is_deleted",
                table: "TenantStripeAccounts",
                newName: "IX_TenantStripeAccounts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_tenant_id_sort_order",
                table: "TenantPlans",
                newName: "IX_TenantPlans_tenant_id_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_tenant_id_name",
                table: "TenantPlans",
                newName: "IX_TenantPlans_tenant_id_name");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_tenant_id",
                table: "TenantPlans",
                newName: "IX_TenantPlans_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_status",
                table: "TenantPlans",
                newName: "IX_TenantPlans_status");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_is_public",
                table: "TenantPlans",
                newName: "IX_TenantPlans_is_public");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_is_deleted",
                table: "TenantPlans",
                newName: "IX_TenantPlans_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_is_active",
                table: "TenantPlans",
                newName: "IX_TenantPlans_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plans_fallback_plan_id",
                table: "TenantPlans",
                newName: "IX_TenantPlans_fallback_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_versions_tenant_plan_id_version_number",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_tenant_plan_id_version_number");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_versions_tenant_plan_id",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_versions_status",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_status");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_versions_is_deleted",
                table: "TenantPlanVersions",
                newName: "IX_TenantPlanVersions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_promotions_tenant_plan_id",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_promotions_tenant_id_code",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_promotions_tenant_id",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_promotions_is_deleted",
                table: "TenantPlanPromotions",
                newName: "IX_TenantPlanPromotions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_prices_tenant_plan_id_currency_billing_cycle",
                table: "TenantPlanPrices",
                newName: "IX_TenantPlanPrices_tenant_plan_id_currency_billing_cycle");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_prices_tenant_plan_id",
                table: "TenantPlanPrices",
                newName: "IX_TenantPlanPrices_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_features_tenant_plan_id_tenant_feature_definiti~",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_tenant_plan_id_tenant_feature_definition~");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_features_tenant_plan_id",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_tenant_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_plan_features_tenant_feature_definition_id",
                table: "TenantPlanFeatures",
                newName: "IX_TenantPlanFeatures_tenant_feature_definition_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_payment_gateways_tenant_id_gateway",
                table: "TenantPaymentGateways",
                newName: "IX_TenantPaymentGateways_tenant_id_gateway");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_overrides_tenant_id_feature_id",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_tenant_id_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_overrides_tenant_id",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_overrides_is_deleted",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_overrides_feature_id",
                table: "TenantFeatureOverrides",
                newName: "IX_TenantFeatureOverrides_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_definitions_tenant_id_key",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_tenant_id_key");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_definitions_tenant_id",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_tenant_feature_definitions_is_deleted",
                table: "TenantFeatureDefinitions",
                newName: "IX_TenantFeatureDefinitions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_stripe_event_logs_stripe_event_id",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_stripe_event_id");

            migrationBuilder.RenameIndex(
                name: "IX_stripe_event_logs_status_processed_at",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_status_processed_at");

            migrationBuilder.RenameIndex(
                name: "IX_stripe_event_logs_is_deleted",
                table: "StripeEventLogs",
                newName: "IX_StripeEventLogs_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_signup_welcome_contents_key",
                table: "SignupWelcomeContents",
                newName: "IX_SignupWelcomeContents_key");

            migrationBuilder.RenameIndex(
                name: "IX_signup_welcome_contents_is_deleted",
                table: "SignupWelcomeContents",
                newName: "IX_SignupWelcomeContents_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_signup_trust_marks_sort_order",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_signup_trust_marks_key",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_key");

            migrationBuilder.RenameIndex(
                name: "IX_signup_trust_marks_is_deleted",
                table: "SignupTrustMarks",
                newName: "IX_SignupTrustMarks_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_signup_session_answers_signup_session_ref_question_key",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_signup_session_ref_question_key");

            migrationBuilder.RenameIndex(
                name: "IX_signup_session_answers_signup_session_ref",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_signup_session_ref");

            migrationBuilder.RenameIndex(
                name: "IX_signup_session_answers_is_deleted",
                table: "SignupSessionAnswers",
                newName: "IX_SignupSessionAnswers_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_signup_customer_logos_sort_order",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_signup_customer_logos_key",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_key");

            migrationBuilder.RenameIndex(
                name: "IX_signup_customer_logos_is_deleted",
                table: "SignupCustomerLogos",
                newName: "IX_SignupCustomerLogos_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_signup_content_settings_key",
                table: "SignupContentSettings",
                newName: "IX_SignupContentSettings_key");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_tenant_id",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_subscription_id_billing_period_e~",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_subscription_id_billing_period_end~");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_is_deleted",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_idempotency_key",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_gateway_transaction_id",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_gateway_status_charge_started_at",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_gateway_status_charge_started_at");

            migrationBuilder.RenameIndex(
                name: "IX_recurring_billing_attempts_gateway_order_id",
                table: "RecurringBillingAttempts",
                newName: "IX_RecurringBillingAttempts_gateway_order_id");

            migrationBuilder.RenameIndex(
                name: "IX_recommendation_rules_recommended_edition_id",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_recommended_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_recommendation_rules_priority",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_priority");

            migrationBuilder.RenameIndex(
                name: "IX_recommendation_rules_is_deleted",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_recommendation_rules_edition_category_id",
                table: "RecommendationRules",
                newName: "IX_RecommendationRules_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_quota_counters_tenant_id_resource_type",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_tenant_id_resource_type");

            migrationBuilder.RenameIndex(
                name: "IX_quota_counters_tenant_id",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_quota_counters_pool_root_tenant_id_resource_type_is_deleted",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_pool_root_tenant_id_resource_type_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_quota_counters_pool_root_tenant_id",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_pool_root_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_quota_counters_is_deleted",
                table: "QuotaCounters",
                newName: "IX_QuotaCounters_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_promotion_redemptions_tenant_id",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_promotion_redemptions_redeemed_at",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_redeemed_at");

            migrationBuilder.RenameIndex(
                name: "IX_promotion_redemptions_promotion_id_email_hash",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_promotion_id_email_hash");

            migrationBuilder.RenameIndex(
                name: "IX_promotion_redemptions_promotion_id",
                table: "PromotionRedemptions",
                newName: "IX_PromotionRedemptions_promotion_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_leads_status",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_status");

            migrationBuilder.RenameIndex(
                name: "IX_platform_leads_requested_at",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_platform_leads_parent_lead_id",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_parent_lead_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_leads_email_company_name_requested_at",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_email_company_name_requested_at");

            migrationBuilder.RenameIndex(
                name: "IX_platform_leads_email",
                table: "PlatformLeads",
                newName: "IX_PlatformLeads_email");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_user_subscription_id",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_user_subscription_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_tenant_stripe_account_id",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_tenant_stripe_account_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_tenant_id_created_at",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_tenant_id_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_tenant_id",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_stripe_payment_intent_id",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_stripe_payment_intent_id");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_status",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_status");

            migrationBuilder.RenameIndex(
                name: "IX_platform_commissions_is_deleted",
                table: "PlatformCommissions",
                newName: "IX_PlatformCommissions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_pending_signup_sessions_status_modified_at_created_at",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_status_modified_at_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_pending_signup_sessions_status_expires_at_is_deleted",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_status_expires_at_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_pending_signup_sessions_session_id",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_session_id");

            migrationBuilder.RenameIndex(
                name: "IX_pending_signup_sessions_is_deleted",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_pending_signup_sessions_contact_email",
                table: "PendingSignupSessions",
                newName: "IX_PendingSignupSessions_contact_email");

            migrationBuilder.RenameIndex(
                name: "IX_paymob_event_logs_status_processed_at",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_status_processed_at");

            migrationBuilder.RenameIndex(
                name: "IX_paymob_event_logs_paymob_event_id",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_paymob_event_id");

            migrationBuilder.RenameIndex(
                name: "IX_paymob_event_logs_is_deleted",
                table: "PaymobEventLogs",
                newName: "IX_PaymobEventLogs_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_payment_transactions_tenant_id",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_payment_transactions_status",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_status");

            migrationBuilder.RenameIndex(
                name: "IX_payment_transactions_is_deleted",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_payment_transactions_invoice_id",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_payment_transactions_gateway_transaction_id",
                table: "PaymentTransactions",
                newName: "IX_PaymentTransactions_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_override_cost_adjustments_override_id",
                table: "OverrideCostAdjustments",
                newName: "IX_OverrideCostAdjustments_override_id");

            migrationBuilder.RenameIndex(
                name: "IX_override_cost_adjustments_is_deleted",
                table: "OverrideCostAdjustments",
                newName: "IX_OverrideCostAdjustments_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_operational_alerts_type",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_type");

            migrationBuilder.RenameIndex(
                name: "IX_operational_alerts_status",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_status");

            migrationBuilder.RenameIndex(
                name: "IX_operational_alerts_severity",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_severity");

            migrationBuilder.RenameIndex(
                name: "IX_operational_alerts_created_at",
                table: "OperationalAlerts",
                newName: "IX_OperationalAlerts_created_at");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_questions_sort_order",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_questions_key",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_key");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_questions_is_deleted",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_questions_edition_category_id",
                table: "OnboardingQuestions",
                newName: "IX_OnboardingQuestions_edition_category_id");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_options_sort_order",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_options_onboarding_question_id_value",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_onboarding_question_id_value");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_options_is_deleted",
                table: "OnboardingAnswerOptions",
                newName: "IX_OnboardingAnswerOptions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_option_conditions_is_deleted",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_option_conditions_depends_on_question_key",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_depends_on_question_key");

            migrationBuilder.RenameIndex(
                name: "IX_onboarding_answer_option_conditions_answer_option_id",
                table: "OnboardingAnswerOptionConditions",
                newName: "IX_OnboardingAnswerOptionConditions_answer_option_id");

            migrationBuilder.RenameIndex(
                name: "IX_lead_communication_logs_sent_by_admin_id",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_sent_by_admin_id");

            migrationBuilder.RenameIndex(
                name: "IX_lead_communication_logs_sent_at",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_sent_at");

            migrationBuilder.RenameIndex(
                name: "IX_lead_communication_logs_lead_id",
                table: "LeadCommunicationLogs",
                newName: "IX_LeadCommunicationLogs_lead_id");

            migrationBuilder.RenameIndex(
                name: "IX_lead_activities_lead_id_occurred_at",
                table: "LeadActivities",
                newName: "IX_LeadActivities_lead_id_occurred_at");

            migrationBuilder.RenameIndex(
                name: "IX_invoice_line_items_is_deleted",
                table: "InvoiceLineItems",
                newName: "IX_InvoiceLineItems_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_invoice_line_items_invoice_id",
                table: "InvoiceLineItems",
                newName: "IX_InvoiceLineItems_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_gateway_price_mappings_gateway_product_id",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_gateway_product_id");

            migrationBuilder.RenameIndex(
                name: "IX_gateway_price_mappings_gateway_plan_id",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_gateway_plan_id");

            migrationBuilder.RenameIndex(
                name: "IX_gateway_price_mappings_edition_price_id_gateway",
                table: "GatewayPriceMappings",
                newName: "IX_GatewayPriceMappings_edition_price_id_gateway");

            migrationBuilder.RenameIndex(
                name: "IX_edition_versions_status",
                table: "EditionVersions",
                newName: "IX_EditionVersions_status");

            migrationBuilder.RenameIndex(
                name: "IX_edition_versions_is_deleted",
                table: "EditionVersions",
                newName: "IX_EditionVersions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_edition_versions_edition_id_version_number",
                table: "EditionVersions",
                newName: "IX_EditionVersions_edition_id_version_number");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_sync_status",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_sync_status");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_stripe_coupon_id",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_stripe_coupon_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_is_deleted",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_is_active",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_is_active");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_edition_id_promo_code",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_edition_id_promo_code");

            migrationBuilder.RenameIndex(
                name: "IX_edition_promotions_edition_id",
                table: "EditionPromotions",
                newName: "IX_EditionPromotions_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_prices_is_deleted",
                table: "EditionPrices",
                newName: "IX_EditionPrices_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_edition_prices_edition_id_currency_billing_cycle",
                table: "EditionPrices",
                newName: "IX_EditionPrices_edition_id_currency_billing_cycle");

            migrationBuilder.RenameIndex(
                name: "IX_edition_prices_edition_id",
                table: "EditionPrices",
                newName: "IX_EditionPrices_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_features_is_deleted",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_edition_features_feature_id",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_features_edition_id_feature_id",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_edition_id_feature_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_features_edition_id",
                table: "EditionFeatures",
                newName: "IX_EditionFeatures_edition_id");

            migrationBuilder.RenameIndex(
                name: "IX_edition_categories_sort_order",
                table: "EditionCategories",
                newName: "IX_EditionCategories_sort_order");

            migrationBuilder.RenameIndex(
                name: "IX_edition_categories_name",
                table: "EditionCategories",
                newName: "IX_EditionCategories_name");

            migrationBuilder.RenameIndex(
                name: "IX_edition_categories_is_deleted",
                table: "EditionCategories",
                newName: "IX_EditionCategories_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_connect_platform_settings_is_deleted",
                table: "ConnectPlatformSettings",
                newName: "IX_ConnectPlatformSettings_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_commission_ledger_entries_tenant_id_status",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_commission_ledger_entries_status",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_status");

            migrationBuilder.RenameIndex(
                name: "IX_commission_ledger_entries_gateway_transaction_id",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_commission_ledger_entries_commission_invoice_id",
                table: "CommissionLedgerEntries",
                newName: "IX_CommissionLedgerEntries_commission_invoice_id");

            migrationBuilder.RenameIndex(
                name: "IX_commission_invoices_tenant_id_status",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_tenant_id_status");

            migrationBuilder.RenameIndex(
                name: "IX_commission_invoices_status_next_retry_at",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_status_next_retry_at");

            migrationBuilder.RenameIndex(
                name: "IX_commission_invoices_invoice_number",
                table: "CommissionInvoices",
                newName: "IX_CommissionInvoices_invoice_number");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_tenant_id",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_status_charge_started_at",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_status_charge_started_at");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_is_deleted",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_idempotency_key",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_idempotency_key");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_gateway_transaction_id",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_gateway_transaction_id");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_gateway_order_id",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_gateway_order_id");

            migrationBuilder.RenameIndex(
                name: "IX_commission_charge_attempts_commission_invoice_id_sequence",
                table: "CommissionChargeAttempts",
                newName: "IX_CommissionChargeAttempts_commission_invoice_id_sequence");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_snapshots_tenant_id_month",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_tenant_id_month");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_snapshots_tenant_id",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_snapshots_month",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_month");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_snapshots_is_deleted",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_snapshots_health_score",
                table: "AnalyticsSnapshots",
                newName: "IX_AnalyticsSnapshots_health_score");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_report_preferences_is_deleted",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_is_deleted");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_report_preferences_cadence",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_cadence");

            migrationBuilder.RenameIndex(
                name: "IX_analytics_report_preferences_admin_id",
                table: "AnalyticsReportPreferences",
                newName: "IX_AnalyticsReportPreferences_admin_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Invoices",
                table: "Invoices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Features",
                table: "Features",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Editions",
                table: "Editions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserSubscriptions",
                table: "UserSubscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TrialNotifications",
                table: "TrialNotifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantSubscriptions",
                table: "TenantSubscriptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantStripeAccounts",
                table: "TenantStripeAccounts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlans",
                table: "TenantPlans",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanVersions",
                table: "TenantPlanVersions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanPromotions",
                table: "TenantPlanPromotions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanPrices",
                table: "TenantPlanPrices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPlanFeatures",
                table: "TenantPlanFeatures",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantPaymentGateways",
                table: "TenantPaymentGateways",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantFeatureOverrides",
                table: "TenantFeatureOverrides",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TenantFeatureDefinitions",
                table: "TenantFeatureDefinitions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StripeEventLogs",
                table: "StripeEventLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupWelcomeContents",
                table: "SignupWelcomeContents",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupTrustMarks",
                table: "SignupTrustMarks",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupSessionAnswers",
                table: "SignupSessionAnswers",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupCustomerLogos",
                table: "SignupCustomerLogos",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SignupContentSettings",
                table: "SignupContentSettings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RecurringBillingAttempts",
                table: "RecurringBillingAttempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RecommendationRules",
                table: "RecommendationRules",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QuotaCounters",
                table: "QuotaCounters",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PromotionRedemptions",
                table: "PromotionRedemptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformLeads",
                table: "PlatformLeads",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatformCommissions",
                table: "PlatformCommissions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PendingSignupSessions",
                table: "PendingSignupSessions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PaymobEventLogs",
                table: "PaymobEventLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PaymentTransactions",
                table: "PaymentTransactions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OverrideCostAdjustments",
                table: "OverrideCostAdjustments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OperationalAlerts",
                table: "OperationalAlerts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingQuestions",
                table: "OnboardingQuestions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingAnswerOptions",
                table: "OnboardingAnswerOptions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_OnboardingAnswerOptionConditions",
                table: "OnboardingAnswerOptionConditions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LeadCommunicationLogs",
                table: "LeadCommunicationLogs",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LeadActivities",
                table: "LeadActivities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_InvoiceLineItems",
                table: "InvoiceLineItems",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_GatewayPriceMappings",
                table: "GatewayPriceMappings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionVersions",
                table: "EditionVersions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionPromotions",
                table: "EditionPromotions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionPrices",
                table: "EditionPrices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionFeatures",
                table: "EditionFeatures",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EditionCategories",
                table: "EditionCategories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConnectPlatformSettings",
                table: "ConnectPlatformSettings",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionLedgerEntries",
                table: "CommissionLedgerEntries",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionInvoices",
                table: "CommissionInvoices",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CommissionChargeAttempts",
                table: "CommissionChargeAttempts",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsSnapshots",
                table: "AnalyticsSnapshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsReportPreferences",
                table: "AnalyticsReportPreferences",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionChargeAttempts_CommissionInvoices_commission_invo~",
                table: "CommissionChargeAttempts",
                column: "commission_invoice_id",
                principalTable: "CommissionInvoices",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invoi~",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id",
                principalTable: "CommissionInvoices",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionFeatures_Editions_edition_id",
                table: "EditionFeatures",
                column: "edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionFeatures_Features_feature_id",
                table: "EditionFeatures",
                column: "feature_id",
                principalTable: "Features",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionPrices_Editions_edition_id",
                table: "EditionPrices",
                column: "edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionPromotions_Editions_edition_id",
                table: "EditionPromotions",
                column: "edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_EditionCategories_edition_category_id",
                table: "Editions",
                column: "edition_category_id",
                principalTable: "EditionCategories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_Editions_fallback_edition_id",
                table: "Editions",
                column: "fallback_edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_EditionVersions_Editions_edition_id",
                table: "EditionVersions",
                column: "edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GatewayPriceMappings_EditionPrices_edition_price_id",
                table: "GatewayPriceMappings",
                column: "edition_price_id",
                principalTable: "EditionPrices",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLineItems_Invoices_invoice_id",
                table: "InvoiceLineItems",
                column: "invoice_id",
                principalTable: "Invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_TenantSubscriptions_subscription_id",
                table: "Invoices",
                column: "subscription_id",
                principalTable: "TenantSubscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeadActivities_PlatformLeads_lead_id",
                table: "LeadActivities",
                column: "lead_id",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LeadCommunicationLogs_PlatformLeads_lead_id",
                table: "LeadCommunicationLogs",
                column: "lead_id",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingAnswerOptionConditions_OnboardingAnswerOptions_an~",
                table: "OnboardingAnswerOptionConditions",
                column: "answer_option_id",
                principalTable: "OnboardingAnswerOptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingAnswerOptions_OnboardingQuestions_onboarding_ques~",
                table: "OnboardingAnswerOptions",
                column: "onboarding_question_id",
                principalTable: "OnboardingQuestions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OnboardingQuestions_EditionCategories_edition_category_id",
                table: "OnboardingQuestions",
                column: "edition_category_id",
                principalTable: "EditionCategories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_override_id",
                table: "OverrideCostAdjustments",
                column: "override_id",
                principalTable: "TenantFeatureOverrides",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransactions_Invoices_invoice_id",
                table: "PaymentTransactions",
                column: "invoice_id",
                principalTable: "Invoices",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformCommissions_TenantStripeAccounts_tenant_stripe_acco~",
                table: "PlatformCommissions",
                column: "tenant_stripe_account_id",
                principalTable: "TenantStripeAccounts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformCommissions_UserSubscriptions_user_subscription_id",
                table: "PlatformCommissions",
                column: "user_subscription_id",
                principalTable: "UserSubscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_parent_lead_id",
                table: "PlatformLeads",
                column: "parent_lead_id",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PromotionRedemptions_EditionPromotions_promotion_id",
                table: "PromotionRedemptions",
                column: "promotion_id",
                principalTable: "EditionPromotions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RecommendationRules_EditionCategories_edition_category_id",
                table: "RecommendationRules",
                column: "edition_category_id",
                principalTable: "EditionCategories",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RecommendationRules_Editions_recommended_edition_id",
                table: "RecommendationRules",
                column: "recommended_edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantFeatureOverrides_Features_feature_id",
                table: "TenantFeatureOverrides",
                column: "feature_id",
                principalTable: "Features",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_tenant_feature_~",
                table: "TenantPlanFeatures",
                column: "tenant_feature_definition_id",
                principalTable: "TenantFeatureDefinitions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanFeatures_TenantPlans_tenant_plan_id",
                table: "TenantPlanFeatures",
                column: "tenant_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanPrices_TenantPlans_tenant_plan_id",
                table: "TenantPlanPrices",
                column: "tenant_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanPromotions_TenantPlans_tenant_plan_id",
                table: "TenantPlanPromotions",
                column: "tenant_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlans_TenantPlans_fallback_plan_id",
                table: "TenantPlans",
                column: "fallback_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantPlanVersions_TenantPlans_tenant_plan_id",
                table: "TenantPlanVersions",
                column: "tenant_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                column: "downgraded_from_edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_edition_id",
                table: "TenantSubscriptions",
                column: "edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_trial_snapshots_TenantSubscriptions_subscription_id",
                table: "trial_snapshots",
                column: "subscription_id",
                principalTable: "TenantSubscriptions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlanPromotions_promotion_id",
                table: "UserSubscriptions",
                column: "promotion_id",
                principalTable: "TenantPlanPromotions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_UserSubscriptions_TenantPlans_tenant_plan_id",
                table: "UserSubscriptions",
                column: "tenant_plan_id",
                principalTable: "TenantPlans",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
