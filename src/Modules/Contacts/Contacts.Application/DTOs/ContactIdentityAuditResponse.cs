namespace Contacts.Application.DTOs;

/// <summary>
/// Aggregate-only counts of active Contact/profile integrity conditions in one tenant.
/// Counts intentionally contain no Contact identifiers, display names, or contact data.
/// </summary>
public sealed record ContactIdentityAuditResponse(
    int PersonContactsWithoutMatchingProfile,
    int OrganizationContactsWithoutMatchingProfile,
    int PersonProfilesWithoutMatchingContact,
    int OrganizationProfilesWithoutMatchingContact,
    int MismatchedPersonProfiles,
    int MismatchedOrganizationProfiles,
    int ContactsWithBothProfiles,
    int TenantOwnershipMismatches
);
