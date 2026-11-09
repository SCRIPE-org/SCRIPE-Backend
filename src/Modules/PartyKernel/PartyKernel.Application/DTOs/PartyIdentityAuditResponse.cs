namespace PartyKernel.Application.DTOs;

/// <summary>
/// Aggregate-only counts of active Party/profile integrity conditions in one tenant.
/// Counts intentionally contain no Party identifiers, display names, or contact data.
/// </summary>
public sealed record PartyIdentityAuditResponse(
    int PersonPartiesWithoutMatchingProfile,
    int OrganizationPartiesWithoutMatchingProfile,
    int PersonProfilesWithoutMatchingParty,
    int OrganizationProfilesWithoutMatchingParty,
    int MismatchedPersonProfiles,
    int MismatchedOrganizationProfiles,
    int PartiesWithBothProfiles,
    int TenantOwnershipMismatches
);
