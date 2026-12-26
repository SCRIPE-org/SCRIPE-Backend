namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// IT security, compliance DPO, and data-integration RBAC permission matrices for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static Dictionary<string, (string Scope, string FlsJson)> BuildItSecPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            users.assign_roles users.bulk_activate users.bulk_deactivate users.bulk_delete
            users.create users.delete users.export users.import users.reset_password
            users.transfer users.update users.view users.view_details analytics.export
            analytics.view analytics.view_children apikeys.create apikeys.delete
            apikeys.update apikeys.view audit.view audit.view_children branches.view
            business-units.view custom-field-groups.create custom-field-groups.delete
            custom-field-groups.reorder custom-field-groups.update custom-field-groups.view
            custom-field-option-sets.bind custom-field-option-sets.create
            custom-field-option-sets.delete custom-field-option-sets.publish
            custom-field-option-sets.update custom-field-option-sets.view
            custom-field-visibility-rules.create custom-field-visibility-rules.delete
            custom-field-visibility-rules.update custom-field-visibility-rules.view
            custom-fields.create custom-fields.delete custom-fields.manage-keys
            custom-fields.update custom-fields.view custom-fields.view-history
            custom-fields.view-usage dashboard.view datatransfer.jobs.view
            datatransfer.presets.view departments.view emails.create emails.view
            identity_providers.create identity_providers.delete identity_providers.update
            identity_providers.view integrations.create integrations.delete
            integrations.update integrations.view legal-entities.view medias.create
            medias.delete medias.update medias.view menus.create menus.customize
            menus.customize_tenant menus.delete menus.manage_links menus.update menus.view
            message-templates.create message-templates.delete message-templates.update
            message-templates.view notifications.create notifications.delete
            notifications.update notifications.view oauth_apps.create oauth_apps.delete
            oauth_apps.update oauth_apps.view permissions.view recycle_bin.restore
            recycle_bin.view roles.clone roles.create roles.delete roles.manage_permissions
            roles.update roles.view security.manage_settings security.view sites.view
            teams.view tenant_security_policy.update tenant_settings.update tenant_settings.view tenants.drill_down
            tenants.manage_quotas tenants.manage_settings tenants.update tenants.view
            tenants.view_admins tenants.view_details tenants.view_roles
            tenants.view_subTenants user_groups.create user_groups.delete user_groups.update
            user_groups.view customer-accounts.assign_group customer-accounts.create customer-accounts.delete customer-accounts.export
            customer-accounts.impersonate customer-accounts.import customer-accounts.reset_password customer-accounts.unlock customer-accounts.update
            customer-accounts.view webhooks.create webhooks.delete webhooks.update webhooks.view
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

    private static Dictionary<
        string,
        (string Scope, string FlsJson)
    > BuildComplianceDpoPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            analytics-events.view audit.export audit.export_pdf audit.view audit.view_children
            compliance_consent.manage compliance_consent.view
            compliance_consent.view_analytics compliance_dashboard.export
            compliance_dashboard.view compliance_data_inventory.manage
            compliance_data_inventory.update compliance_data_inventory.view
            compliance_dsr.cancel compliance_dsr.create compliance_dsr.execute
            compliance_dsr.review compliance_dsr.update compliance_dsr.view
            compliance_regulations.manage compliance_regulations.view
            compliance_reports.generate compliance_reports.view compliance_retention.manage
            compliance_retention.update compliance_retention.view contact-points.view
            crm.accounts.read crm.contacts.read crm.leads.read crm.opportunities.read
            custom-fields.export custom-fields.view custom-fields.view-history
            custom-fields.view-sensitive custom-fields.view-usage dashboard.view
            datatransfer.jobs.view datatransfer.presets.view medias.view merge-candidates.view
            notifications.view contacts.audit contacts.view organization-profiles.view
            person-profiles.view contact-relationships.view contact-roles.view security.view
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

    private static Dictionary<string, (string Scope, string FlsJson)> BuildDataIntPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            analytics-events.view apikeys.create apikeys.delete apikeys.update apikeys.view
            branches.view business-units.view contact-points.create contact-points.delete
            contact-points.export contact-points.import contact-points.update
            contact-points.view crm.accounts.export crm.accounts.import crm.accounts.read
            crm.accounts.view crm.activities.export crm.activities.import crm.activities.read
            crm.activities.view crm.contacts.export crm.contacts.import crm.contacts.read
            crm.contacts.view crm.leads.export crm.leads.import crm.leads.read crm.leads.view
            crm.overview.read crm.pipelines.read crm.reports.export crm.reports.read
            custom-field-groups.create custom-field-groups.delete custom-field-groups.reorder
            custom-field-groups.update custom-field-groups.view custom-field-option-sets.bind
            custom-field-option-sets.create custom-field-option-sets.delete
            custom-field-option-sets.publish custom-field-option-sets.update
            custom-field-option-sets.view custom-field-visibility-rules.create
            custom-field-visibility-rules.delete custom-field-visibility-rules.update
            custom-field-visibility-rules.view custom-fields.create custom-fields.delete
            custom-fields.export custom-fields.manage-keys custom-fields.update
            custom-fields.view custom-fields.view-history custom-fields.view-sensitive
            custom-fields.view-usage dashboard.view datatransfer.jobs.manage
            datatransfer.jobs.view datatransfer.migrations.execute datatransfer.presets.manage
            datatransfer.presets.view departments.view integrations.create integrations.delete
            integrations.update integrations.view legal-entities.view medias.create
            medias.view merge-candidates.create merge-candidates.delete
            merge-candidates.update merge-candidates.view notifications.view contacts.audit
            contacts.create contacts.delete contacts.export contacts.import contacts.update
            contacts.view organization-profiles.create organization-profiles.delete
            organization-profiles.export organization-profiles.import organization-profiles.update
            organization-profiles.view person-profiles.create person-profiles.delete
            person-profiles.export person-profiles.import person-profiles.update person-profiles.view
            contact-relationships.create contact-relationships.delete contact-relationships.update
            contact-relationships.view contact-roles.create contact-roles.delete contact-roles.update
            contact-roles.view sites.view teams.view webhooks.create webhooks.delete
            webhooks.update webhooks.view work-items.view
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
                """
                crm.opportunities.export crm.opportunities.import crm.opportunities.read
                crm.opportunities.view
                """
            )
        );
}
