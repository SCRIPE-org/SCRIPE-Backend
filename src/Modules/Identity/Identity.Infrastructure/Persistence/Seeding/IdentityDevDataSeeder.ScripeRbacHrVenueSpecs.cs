namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// HR and venue operations RBAC permission matrices for the <c>SCRIPE</c> internal tenant.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static Dictionary<string, (string Scope, string FlsJson)> BuildHrMgrPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            branches.create branches.delete branches.update branches.view
            business-units.create business-units.delete business-units.update
            business-units.view certifications.create certifications.delete
            certifications.update certifications.view contact-points.create
            contact-points.update contact-points.view custom-fields.view
            custom-fields.view-sensitive dashboard.view datatransfer.jobs.view
            datatransfer.presets.view departments.create departments.delete departments.update
            departments.view emails.create emails.view employment-records.create
            employment-records.delete employment-records.update employment-records.view
            legal-entities.create legal-entities.delete legal-entities.update
            legal-entities.view medias.create medias.view notifications.create
            notifications.view contacts.create contacts.update contacts.view person-profiles.create
            person-profiles.update person-profiles.view qualifications.create qualifications.delete
            qualifications.update qualifications.view sites.create sites.delete sites.update
            sites.view staff-assignments.create staff-assignments.delete
            staff-assignments.update staff-assignments.view staff-availabilities.create
            staff-availabilities.delete staff-availabilities.update staff-availabilities.view
            staff-competencies.create staff-competencies.delete staff-competencies.update
            staff-competencies.view staff-members.create staff-members.delete
            staff-members.update staff-members.view teams.create teams.delete teams.update
            teams.view work-items.create work-items.delete work-items.update work-items.view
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

    private static Dictionary<string, (string Scope, string FlsJson)> BuildVenueOpsPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            availability-calendars.create availability-calendars.update
            availability-calendars.view availability-exceptions.create
            availability-exceptions.update availability-exceptions.view
            availability-search.view blackouts.create blackouts.delete blackouts.update
            blackouts.view booking-holds.create booking-holds.view booking-requests.create
            booking-requests.view branches.view catalog-pricing.calculate-quote.view
            catalog-pricing.publish-offering.manage catalog-pricing.validate-eligibility.view
            catalog-pricing.view-commercials.view contact-points.create contact-points.update
            contact-points.view dashboard.view datatransfer.jobs.view facilities.create
            facilities.delete facilities.update facilities.view
            facility-resource-profiles.create facility-resource-profiles.delete
            facility-resource-profiles.update facility-resource-profiles.view
            finance.payments.view finance.receipts.create finance.receivables.view
            maintenance-blocks.create maintenance-blocks.delete maintenance-blocks.update
            maintenance-blocks.view medias.create medias.view notifications.view
            contacts.create contacts.update contacts.view person-profiles.create person-profiles.update
            person-profiles.view reservations.cancel reservations.change-resource
            reservations.check-in reservations.complete reservations.confirm
            reservations.create reservations.no-show reservations.reschedule
            reservations.update reservations.view schedulable-resources.create
            schedulable-resources.delete schedulable-resources.update
            schedulable-resources.view sites.view staff-assignments.create
            staff-assignments.update staff-assignments.view staff-availabilities.view
            staff-members.view teams.view venue-attention.view venue-dashboard.view
            venue-profiles.create venue-profiles.delete venue-profiles.update
            venue-profiles.view venue-reports.view venue.scope.override work-items.create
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
            ),
            (
                "own_tenant",
                "[\"estimatedAmount\", \"closeNotes\"]",
                "crm.opportunities.read crm.opportunities.stage"
            )
        );

    private static Dictionary<string, (string Scope, string FlsJson)> BuildHrCoordPermissions() =>
        BuildRolePermissionMap(
            "own_tenant",
            """
            branches.view business-units.view certifications.create certifications.update
            certifications.view contact-points.view dashboard.view departments.view
            legal-entities.view notifications.view person-profiles.create person-profiles.update
            person-profiles.view qualifications.create qualifications.update qualifications.view
            sites.view staff-assignments.create staff-assignments.update
            staff-assignments.view staff-availabilities.create staff-availabilities.update
            staff-availabilities.view staff-competencies.create staff-competencies.update
            staff-competencies.view staff-members.create staff-members.update
            staff-members.view teams.view work-items.create work-items.update work-items.view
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
                "[\"startDate\", \"endDate\", \"employmentType\"]",
                "employment-records.view"
            )
        );

    private static Dictionary<
        string,
        (string Scope, string FlsJson)
    > BuildVenueCoordPermissions() =>
        BuildRolePermissionMap(
            "own",
            """
            availability-calendars.view availability-exceptions.view availability-search.view
            blackouts.view booking-holds.create booking-holds.view booking-requests.create
            booking-requests.view contact-points.view dashboard.view facilities.view
            facility-resource-profiles.view identity_context.devices_manage
            identity_context.scopes_manage identity_context.scopes_view
            identity_context.switch maintenance-blocks.create maintenance-blocks.view
            medias.view notifications.view contacts.view person-profiles.view profile.update
            profile.view reservations.cancel reservations.change-resource
            reservations.check-in reservations.complete reservations.confirm
            reservations.create reservations.no-show reservations.reschedule
            reservations.update reservations.view schedulable-resources.view tenants.view_self
            venue-attention.view venue-dashboard.view venue-profiles.view venue-reports.view
            """
        );
}
