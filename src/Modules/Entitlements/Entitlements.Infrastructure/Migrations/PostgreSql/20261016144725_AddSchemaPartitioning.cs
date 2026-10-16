using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "entitlements");

            migrationBuilder.RenameTable(
                name: "user_subscriptions",
                newName: "user_subscriptions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "trial_snapshots",
                newName: "trial_snapshots",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "trial_notifications",
                newName: "trial_notifications",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_subscriptions",
                newName: "tenant_subscriptions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_stripe_accounts",
                newName: "tenant_stripe_accounts",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_plans",
                newName: "tenant_plans",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_plan_versions",
                newName: "tenant_plan_versions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_plan_promotions",
                newName: "tenant_plan_promotions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_plan_prices",
                newName: "tenant_plan_prices",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_plan_features",
                newName: "tenant_plan_features",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_payment_gateways",
                newName: "tenant_payment_gateways",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_feature_overrides",
                newName: "tenant_feature_overrides",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "tenant_feature_definitions",
                newName: "tenant_feature_definitions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "stripe_event_logs",
                newName: "stripe_event_logs",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "signup_welcome_contents",
                newName: "signup_welcome_contents",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "signup_trust_marks",
                newName: "signup_trust_marks",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "signup_session_answers",
                newName: "signup_session_answers",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "signup_customer_logos",
                newName: "signup_customer_logos",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "signup_content_settings",
                newName: "signup_content_settings",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "recurring_billing_attempts",
                newName: "recurring_billing_attempts",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "recommendation_rules",
                newName: "recommendation_rules",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "quota_counters",
                newName: "quota_counters",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "promotion_redemptions",
                newName: "promotion_redemptions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "platform_leads",
                newName: "platform_leads",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "platform_commissions",
                newName: "platform_commissions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "pending_signup_sessions",
                newName: "pending_signup_sessions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "paymob_event_logs",
                newName: "paymob_event_logs",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "payment_transactions",
                newName: "payment_transactions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "override_cost_adjustments",
                newName: "override_cost_adjustments",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "operational_alerts",
                newName: "operational_alerts",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "onboarding_questions",
                newName: "onboarding_questions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_options",
                newName: "onboarding_answer_options",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_option_conditions",
                newName: "onboarding_answer_option_conditions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "lead_communication_logs",
                newName: "lead_communication_logs",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "lead_activities",
                newName: "lead_activities",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "invoices",
                newName: "invoices",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "invoice_line_items",
                newName: "invoice_line_items",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "gateway_price_mappings",
                newName: "gateway_price_mappings",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "features",
                newName: "features",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "editions",
                newName: "editions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "edition_versions",
                newName: "edition_versions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "edition_promotions",
                newName: "edition_promotions",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "edition_prices",
                newName: "edition_prices",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "edition_features",
                newName: "edition_features",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "edition_categories",
                newName: "edition_categories",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "dunning_notifications",
                newName: "dunning_notifications",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "connect_platform_settings",
                newName: "connect_platform_settings",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "commission_ledger_entries",
                newName: "commission_ledger_entries",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "commission_invoices",
                newName: "commission_invoices",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "commission_charge_attempts",
                newName: "commission_charge_attempts",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "analytics_snapshots",
                newName: "analytics_snapshots",
                newSchema: "entitlements");

            migrationBuilder.RenameTable(
                name: "analytics_report_preferences",
                newName: "analytics_report_preferences",
                newSchema: "entitlements");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "user_subscriptions",
                schema: "entitlements",
                newName: "user_subscriptions");

            migrationBuilder.RenameTable(
                name: "trial_snapshots",
                schema: "entitlements",
                newName: "trial_snapshots");

            migrationBuilder.RenameTable(
                name: "trial_notifications",
                schema: "entitlements",
                newName: "trial_notifications");

            migrationBuilder.RenameTable(
                name: "tenant_subscriptions",
                schema: "entitlements",
                newName: "tenant_subscriptions");

            migrationBuilder.RenameTable(
                name: "tenant_stripe_accounts",
                schema: "entitlements",
                newName: "tenant_stripe_accounts");

            migrationBuilder.RenameTable(
                name: "tenant_plans",
                schema: "entitlements",
                newName: "tenant_plans");

            migrationBuilder.RenameTable(
                name: "tenant_plan_versions",
                schema: "entitlements",
                newName: "tenant_plan_versions");

            migrationBuilder.RenameTable(
                name: "tenant_plan_promotions",
                schema: "entitlements",
                newName: "tenant_plan_promotions");

            migrationBuilder.RenameTable(
                name: "tenant_plan_prices",
                schema: "entitlements",
                newName: "tenant_plan_prices");

            migrationBuilder.RenameTable(
                name: "tenant_plan_features",
                schema: "entitlements",
                newName: "tenant_plan_features");

            migrationBuilder.RenameTable(
                name: "tenant_payment_gateways",
                schema: "entitlements",
                newName: "tenant_payment_gateways");

            migrationBuilder.RenameTable(
                name: "tenant_feature_overrides",
                schema: "entitlements",
                newName: "tenant_feature_overrides");

            migrationBuilder.RenameTable(
                name: "tenant_feature_definitions",
                schema: "entitlements",
                newName: "tenant_feature_definitions");

            migrationBuilder.RenameTable(
                name: "stripe_event_logs",
                schema: "entitlements",
                newName: "stripe_event_logs");

            migrationBuilder.RenameTable(
                name: "signup_welcome_contents",
                schema: "entitlements",
                newName: "signup_welcome_contents");

            migrationBuilder.RenameTable(
                name: "signup_trust_marks",
                schema: "entitlements",
                newName: "signup_trust_marks");

            migrationBuilder.RenameTable(
                name: "signup_session_answers",
                schema: "entitlements",
                newName: "signup_session_answers");

            migrationBuilder.RenameTable(
                name: "signup_customer_logos",
                schema: "entitlements",
                newName: "signup_customer_logos");

            migrationBuilder.RenameTable(
                name: "signup_content_settings",
                schema: "entitlements",
                newName: "signup_content_settings");

            migrationBuilder.RenameTable(
                name: "recurring_billing_attempts",
                schema: "entitlements",
                newName: "recurring_billing_attempts");

            migrationBuilder.RenameTable(
                name: "recommendation_rules",
                schema: "entitlements",
                newName: "recommendation_rules");

            migrationBuilder.RenameTable(
                name: "quota_counters",
                schema: "entitlements",
                newName: "quota_counters");

            migrationBuilder.RenameTable(
                name: "promotion_redemptions",
                schema: "entitlements",
                newName: "promotion_redemptions");

            migrationBuilder.RenameTable(
                name: "platform_leads",
                schema: "entitlements",
                newName: "platform_leads");

            migrationBuilder.RenameTable(
                name: "platform_commissions",
                schema: "entitlements",
                newName: "platform_commissions");

            migrationBuilder.RenameTable(
                name: "pending_signup_sessions",
                schema: "entitlements",
                newName: "pending_signup_sessions");

            migrationBuilder.RenameTable(
                name: "paymob_event_logs",
                schema: "entitlements",
                newName: "paymob_event_logs");

            migrationBuilder.RenameTable(
                name: "payment_transactions",
                schema: "entitlements",
                newName: "payment_transactions");

            migrationBuilder.RenameTable(
                name: "override_cost_adjustments",
                schema: "entitlements",
                newName: "override_cost_adjustments");

            migrationBuilder.RenameTable(
                name: "operational_alerts",
                schema: "entitlements",
                newName: "operational_alerts");

            migrationBuilder.RenameTable(
                name: "onboarding_questions",
                schema: "entitlements",
                newName: "onboarding_questions");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_options",
                schema: "entitlements",
                newName: "onboarding_answer_options");

            migrationBuilder.RenameTable(
                name: "onboarding_answer_option_conditions",
                schema: "entitlements",
                newName: "onboarding_answer_option_conditions");

            migrationBuilder.RenameTable(
                name: "lead_communication_logs",
                schema: "entitlements",
                newName: "lead_communication_logs");

            migrationBuilder.RenameTable(
                name: "lead_activities",
                schema: "entitlements",
                newName: "lead_activities");

            migrationBuilder.RenameTable(
                name: "invoices",
                schema: "entitlements",
                newName: "invoices");

            migrationBuilder.RenameTable(
                name: "invoice_line_items",
                schema: "entitlements",
                newName: "invoice_line_items");

            migrationBuilder.RenameTable(
                name: "gateway_price_mappings",
                schema: "entitlements",
                newName: "gateway_price_mappings");

            migrationBuilder.RenameTable(
                name: "features",
                schema: "entitlements",
                newName: "features");

            migrationBuilder.RenameTable(
                name: "editions",
                schema: "entitlements",
                newName: "editions");

            migrationBuilder.RenameTable(
                name: "edition_versions",
                schema: "entitlements",
                newName: "edition_versions");

            migrationBuilder.RenameTable(
                name: "edition_promotions",
                schema: "entitlements",
                newName: "edition_promotions");

            migrationBuilder.RenameTable(
                name: "edition_prices",
                schema: "entitlements",
                newName: "edition_prices");

            migrationBuilder.RenameTable(
                name: "edition_features",
                schema: "entitlements",
                newName: "edition_features");

            migrationBuilder.RenameTable(
                name: "edition_categories",
                schema: "entitlements",
                newName: "edition_categories");

            migrationBuilder.RenameTable(
                name: "dunning_notifications",
                schema: "entitlements",
                newName: "dunning_notifications");

            migrationBuilder.RenameTable(
                name: "connect_platform_settings",
                schema: "entitlements",
                newName: "connect_platform_settings");

            migrationBuilder.RenameTable(
                name: "commission_ledger_entries",
                schema: "entitlements",
                newName: "commission_ledger_entries");

            migrationBuilder.RenameTable(
                name: "commission_invoices",
                schema: "entitlements",
                newName: "commission_invoices");

            migrationBuilder.RenameTable(
                name: "commission_charge_attempts",
                schema: "entitlements",
                newName: "commission_charge_attempts");

            migrationBuilder.RenameTable(
                name: "analytics_snapshots",
                schema: "entitlements",
                newName: "analytics_snapshots");

            migrationBuilder.RenameTable(
                name: "analytics_report_preferences",
                schema: "entitlements",
                newName: "analytics_report_preferences");
        }
    }
}
