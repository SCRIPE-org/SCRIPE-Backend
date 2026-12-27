namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Executive leadership, audit, and default employee RBAC permission matrices for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static Dictionary<string, (string Scope, string FlsJson)> BuildExecLeadPermissions() =>
        BuildRolePermissionMap(
            "hierarchy",
            """
            users.view users.view_details analytics-events.view analytics.view
            analytics.view_children audit.view branches.view business-units.view
            catalog-pricing.calculate-quote.view catalog-pricing.view-commercials.view
            compliance_dashboard.view compliance_regulations.view compliance_reports.view
            crm.accounts.read crm.activities.read crm.approvals.decide crm.contacts.read
            crm.leads.read crm.opportunities.read
            crm.overview.read crm.pipelines.read crm.reports.export crm.reports.read
            dashboard.view departments.view facilities.view finance.payments.view
            finance.receivables.view legal-entities.view notifications.view contacts.view
            organization-profiles.view person-profiles.view permissions.view reservations.view
            roles.view security.view staff-members.view teams.view tenant_plans.view
            tenants.view_users tenants.view_details tenants.view_roles
            tenants.view_subTenants user_groups.view customer_account_subscriptions.view
            venue-dashboard.view venue-reports.view work-items.create work-items.update
            work-items.view
            """,
            (
                "own",
                "[]",
                """
                identity_context.devices_manage identity_context.scopes_manage
                identity_context.scopes_view identity_context.switch profile.update
                profile.view tenants.view_self
                """
            )
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildAuditorPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            users.view users.view_details analytics-events.view analytics.view
            analytics.view_children apikeys.view availability-calendars.view
            availability-exceptions.view availability-search.view blackouts.view
            booking-holds.view booking-requests.view branches.view business-units.view
            catalog-pricing.calculate-quote.view catalog-pricing.validate-eligibility.view
            catalog-pricing.view-commercials.view certifications.view compliance_consent.view
            compliance_consent.view_analytics compliance_dashboard.view
            compliance_data_inventory.view compliance_dsr.view compliance_regulations.view
            compliance_reports.view compliance_retention.view contact-points.view
            crm.accounts.read crm.accounts.view crm.activities.read crm.activities.view
            crm.contacts.read crm.contacts.view crm.leads.read crm.leads.view
            crm.overview.read crm.pipelines.read crm.reports.read custom-field-groups.view
            custom-field-option-sets.view custom-field-visibility-rules.view
            custom-fields.view custom-fields.view-history custom-fields.view-usage
            dashboard.view datatransfer.jobs.view datatransfer.presets.view departments.view
            emails.view facilities.view facility-resource-profiles.view finance.payments.view
            finance.receivables.view identity_providers.view integrations.view
            legal-entities.view maintenance-blocks.view medias.view menus.view
            merge-candidates.view message-templates.view notifications.view oauth_apps.view
            contacts.view organization-profiles.view person-profiles.view contact-relationships.view
            contact-roles.view permissions.view qualifications.view recycle_bin.view
            reservations.view roles.view schedulable-resources.view security.view sites.view
            staff-assignments.view staff-availabilities.view staff-competencies.view
            staff-members.view teams.view tenant_feature_definitions.view
            tenant_payment_gateways.view tenant_plan_promotions.view tenant_plans.view
            tenant_settings.view tenant_stripe_connect.view tenants.view tenants.view_users
            tenants.view_details tenants.view_roles tenants.view_subTenants user_groups.view
            customer_account_subscriptions.view customer-accounts.view venue-attention.view venue-dashboard.view
            venue-profiles.view venue-reports.view webhooks.view work-items.view
            """,
            (
                "own",
                "[]",
                """
                identity_context.devices_manage identity_context.scopes_manage
                identity_context.scopes_view identity_context.switch profile.update
                profile.view tenants.view_self
                """
            ),
            (
                "own_tenant",
                "[\"closeNotes\", \"approvalEvidenceRef\"]",
                "crm.opportunities.read crm.opportunities.view"
            ),
            ("own_tenant", "[\"ipAddress\", \"userAgent\"]", "audit.view audit.view_children"),
            ("own_tenant", "[\"startDate\", \"endDate\"]", "employment-records.view")
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildEmployeePermissions() =>
        BuildRolePermissionMap(
            "own",
            """
            availability-search.view dashboard.view identity_context.devices_manage
            identity_context.scopes_manage identity_context.scopes_view
            identity_context.switch medias.view notifications.view profile.update profile.view
            tenants.view_self venue-dashboard.view work-items.create work-items.update
            work-items.view
            """
        );
}
