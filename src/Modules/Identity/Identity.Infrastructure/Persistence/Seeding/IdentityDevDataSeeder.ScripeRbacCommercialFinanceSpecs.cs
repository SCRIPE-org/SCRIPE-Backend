namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Commercial CRM and finance RBAC permission matrices for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static Dictionary<
        string,
        (string Scope, string FlsJson)
    > BuildCrmManagerPermissions() =>
        BuildRolePermissionMap(
            "hierarchy",
            """
            crm.accounts.create crm.accounts.export crm.accounts.import crm.accounts.read
            crm.accounts.update crm.accounts.view crm.activities.create crm.activities.export
            crm.activities.followup crm.activities.import crm.activities.read
            crm.activities.view crm.communications.send crm.contacts.create
            crm.contacts.export crm.contacts.import crm.contacts.read crm.contacts.update
            crm.contacts.view crm.leads.create crm.leads.export crm.leads.import
            crm.leads.qualify crm.leads.read crm.leads.update crm.leads.view
            crm.opportunities.close crm.opportunities.create crm.opportunities.export
            crm.opportunities.import crm.opportunities.read crm.opportunities.reopen
            crm.opportunities.stage crm.opportunities.stage.override crm.opportunities.update
            crm.opportunities.view crm.overview.read crm.pipelines.manage crm.pipelines.read
            crm.records.assign crm.reports.export crm.reports.read crm.roles.manage_scoped
            crm.settings.manage crm.workflow_roles.manage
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
                "[]",
                """
                analytics-events.view catalog-pricing.apply-contract-rate.manage
                catalog-pricing.apply-discount-tax.manage
                catalog-pricing.calculate-quote.view
                catalog-pricing.validate-eligibility.view
                catalog-pricing.view-commercials.view contact-points.create
                contact-points.update contact-points.view custom-fields.view dashboard.view
                datatransfer.jobs.manage datatransfer.jobs.view datatransfer.presets.manage
                datatransfer.presets.view emails.create emails.view facilities.view
                medias.create medias.view message-templates.view notifications.create
                notifications.view parties.create parties.update parties.view
                party-organizations.create party-organizations.update
                party-organizations.view party-people.create party-people.update
                party-people.view staff-members.view teams.view work-items.create
                work-items.delete work-items.update work-items.view
                """
            )
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildFinCtrlPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            analytics-events.view analytics.export analytics.view
            catalog-pricing.apply-contract-rate.manage
            catalog-pricing.apply-discount-tax.manage catalog-pricing.calculate-quote.view
            catalog-pricing.create-catalog-item.manage
            catalog-pricing.create-price-book-version.manage
            catalog-pricing.override-price.manage catalog-pricing.publish-offering.manage
            catalog-pricing.retire-offering.manage catalog-pricing.set-price-rule.manage
            catalog-pricing.snapshot-price.manage catalog-pricing.validate-eligibility.view
            catalog-pricing.view-commercials.view contact-points.view crm.accounts.read
            crm.opportunities.read crm.opportunities.stage.override crm.overview.read
            crm.reports.export crm.reports.read dashboard.view datatransfer.jobs.view
            datatransfer.presets.view emails.view facilities.view
            finance.accounts.create finance.accounts.delete finance.accounts.update
            finance.accounts.view finance.expense-categories.manage finance.expense-reports.view
            finance.expenses.approve finance.expenses.cancel finance.expenses.create
            finance.expenses.post finance.expenses.reject finance.expenses.submit
            finance.expenses.update finance.expenses.view finance.journals.approve finance.journals.create
            finance.journals.delete finance.journals.post finance.journals.reverse
            finance.journals.update finance.journals.view finance.ledger.view finance.payment-allocations.update finance.payments.create
            finance.payments.view finance.periods.close finance.periods.create
            finance.periods.lock finance.periods.reopen finance.periods.update
            finance.periods.view finance.receipts.create finance.receivables.create
            finance.receivables.view finance.refunds.approve finance.trial-balance.view legal-entities.view
            notifications.view parties.view party-organizations.view
            party-people.view reservations.view tenant_feature_definitions.create
            tenant_feature_definitions.delete tenant_feature_definitions.update
            tenant_feature_definitions.view tenant_payment_gateways.configure
            tenant_payment_gateways.remove tenant_payment_gateways.update
            tenant_payment_gateways.verify tenant_payment_gateways.view
            tenant_plan_promotions.create tenant_plan_promotions.delete
            tenant_plan_promotions.update tenant_plan_promotions.view tenant_plans.create
            tenant_plans.delete tenant_plans.update tenant_plans.view
            tenant_stripe_connect.manage tenant_stripe_connect.view user_subscriptions.create
            user_subscriptions.delete user_subscriptions.update user_subscriptions.view
            work-items.create work-items.view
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
    > BuildCrmSalesRepPermissions() =>
        BuildRolePermissionMap(
            "own",
            """
            catalog-pricing.calculate-quote.view catalog-pricing.view-commercials.view
            contact-points.create contact-points.view crm.accounts.create crm.accounts.read
            crm.accounts.update crm.accounts.view crm.activities.create
            crm.activities.followup crm.activities.read crm.activities.view
            crm.communications.send crm.contacts.create crm.contacts.read crm.contacts.update
            crm.contacts.view crm.leads.create crm.leads.qualify crm.leads.read
            crm.leads.update crm.leads.view crm.overview.read crm.pipelines.read
            crm.reports.read dashboard.view emails.create emails.view
            identity_context.devices_manage identity_context.scopes_manage
            identity_context.scopes_view identity_context.switch medias.view
            notifications.view parties.create parties.view party-people.create
            party-people.view profile.update profile.view tenants.view_self work-items.create
            work-items.update work-items.view
            """,
            (
                "own",
                "[\"estimatedAmount\", \"closeNotes\", \"approvalEvidenceRef\"]",
                """
                crm.opportunities.close crm.opportunities.create crm.opportunities.read
                crm.opportunities.stage crm.opportunities.update crm.opportunities.view
                """
            )
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildFinAcctPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            catalog-pricing.calculate-quote.view catalog-pricing.validate-eligibility.view
            catalog-pricing.view-commercials.view dashboard.view
            finance.expense-reports.view finance.expenses.create finance.expenses.submit
            finance.expenses.update finance.expenses.view
            finance.payment-allocations.update finance.receipts.create
            finance.receivables.create finance.receivables.view notifications.view
            parties.view party-organizations.view reservations.view
            tenant_payment_gateways.view tenant_plans.view tenant_stripe_connect.view
            user_subscriptions.view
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
                "[\"externalReference\", \"reason\"]",
                "finance.payments.create finance.payments.view"
            )
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildCrmSdrPermissions() =>
        BuildRolePermissionMap(
            "own",
            """
            contact-points.create contact-points.view crm.accounts.read crm.accounts.view
            crm.activities.create crm.activities.followup crm.activities.read
            crm.activities.view crm.communications.send crm.contacts.create crm.contacts.read
            crm.contacts.update crm.contacts.view crm.leads.create crm.leads.qualify
            crm.leads.read crm.leads.update crm.leads.view crm.overview.read
            crm.pipelines.read dashboard.view identity_context.devices_manage
            identity_context.scopes_manage identity_context.scopes_view
            identity_context.switch notifications.view parties.create parties.view
            party-people.create party-people.view profile.update profile.view
            tenants.view_self work-items.create work-items.view
            """,
            (
                "own",
                "[\"estimatedAmount\", \"discountPercent\", \"closeNotes\", \"approvalEvidenceRef\"]",
                "crm.opportunities.read crm.opportunities.view"
            )
        );
}
