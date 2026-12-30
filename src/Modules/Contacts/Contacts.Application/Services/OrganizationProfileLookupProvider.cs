using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Services;

/// <summary>Safe shared-picker adapter for Organization identities; TaxId is never projected or searched.</summary>
public sealed class OrganizationProfileLookupProvider(
    IContactEntityLookupReader reader,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string ContactOrganizationKey = "contacts.organization";

    public IReadOnlyList<string> HandledKeys { get; } = [ContactOrganizationKey];
    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (
            !string.Equals(
                request.EntityTypeKey,
                ContactOrganizationKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var visibility = await GetVisibilityAsync(ct);
        return await reader.SearchAsync(ContactType.Organization, request, scope, visibility, ct);
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (!string.Equals(entityTypeKey, ContactOrganizationKey, StringComparison.OrdinalIgnoreCase))
            return null;

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveAsync(ContactType.Organization, entityId, scope, visibility, ct);
    }

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (
            !string.Equals(entityTypeKey, ContactOrganizationKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        }

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveByNaturalKeysBatchAsync(
            ContactType.Organization,
            naturalKeys,
            scope,
            visibility,
            ct
        );
    }

    private async Task<ContactLookupFieldVisibility> GetVisibilityAsync(CancellationToken ct)
    {
        var contactFields = await restrictedFields.GetRestrictedFieldsAsync("contacts", ct);
        var organizationFields = await restrictedFields.GetRestrictedFieldsAsync(
            "organization-profiles",
            ct
        );
        return new ContactLookupFieldVisibility(
            DisplayName: !contactFields.Contains("DisplayName"),
            FullName: false,
            FirstName: false,
            LastName: false,
            GivenName: false,
            MiddleNames: false,
            FamilyName: false,
            LegalName: !organizationFields.Contains("LegalName"),
            IsActive: !organizationFields.Contains("IsActive")
        );
    }
}
