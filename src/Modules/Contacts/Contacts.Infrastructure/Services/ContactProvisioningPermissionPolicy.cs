using Core.Application.Abstractions;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Declarative caller authorization policy for cross-module party provisioning.
/// Maps party-kernel capabilities and authorized integration caller scopes without scattering
/// module permission strings across persistence write helpers.
/// </summary>
internal static class ContactProvisioningPermissionPolicy
{
    private static readonly string[] PersonCapabilityPermissions =
    [
        "person-profiles.create",
        "person-profiles.import",
        "contacts.create",
        "crm.contacts.create",
        "crm.contacts.import",
        "crm.contacts.update",
        "crm.leads.convert",
        "crm.leads.update",
    ];

    private static readonly string[] OrganizationCapabilityPermissions =
    [
        "organization-profiles.create",
        "organization-profiles.import",
        "contacts.create",
        "crm.accounts.create",
        "crm.accounts.import",
        "crm.accounts.update",
        "crm.leads.convert",
    ];

    public static bool CanProvisionContact(ICurrentUser currentUser, bool isPerson)
    {
        if (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin)
            return true;

        var capabilities = isPerson
            ? PersonCapabilityPermissions
            : OrganizationCapabilityPermissions;
        foreach (var permission in capabilities)
        {
            if (currentUser.HasPermission(permission))
                return true;
        }

        return false;
    }
}
