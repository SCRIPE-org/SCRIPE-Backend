using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Services;

/// <summary>Safe shared-picker adapter for Person identities.</summary>
public sealed class PersonProfileLookupProvider(
    IContactEntityLookupReader reader,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string ContactPersonKey = "contacts.person";

    public IReadOnlyList<string> HandledKeys { get; } = [ContactPersonKey];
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
                ContactPersonKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var visibility = await GetVisibilityAsync(ct);
        return await reader.SearchAsync(ContactType.Person, request, scope, visibility, ct);
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (!string.Equals(entityTypeKey, ContactPersonKey, StringComparison.OrdinalIgnoreCase))
            return null;

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveAsync(ContactType.Person, entityId, scope, visibility, ct);
    }

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (
            !string.Equals(entityTypeKey, ContactPersonKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        }

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveByNaturalKeysBatchAsync(
            ContactType.Person,
            naturalKeys,
            scope,
            visibility,
            ct
        );
    }

    private async Task<ContactLookupFieldVisibility> GetVisibilityAsync(CancellationToken ct)
    {
        var contactFields = await restrictedFields.GetRestrictedFieldsAsync("contacts", ct);
        var personFields = await restrictedFields.GetRestrictedFieldsAsync("person-profiles", ct);
        return new ContactLookupFieldVisibility(
            DisplayName: !contactFields.Contains("DisplayName"),
            FullName: !personFields.Contains("FullName"),
            FirstName: !personFields.Contains("FirstName"),
            LastName: !personFields.Contains("LastName"),
            GivenName: !personFields.Contains("GivenName"),
            MiddleNames: !personFields.Contains("MiddleNames"),
            FamilyName: !personFields.Contains("FamilyName"),
            LegalName: false,
            IsActive: !personFields.Contains("IsActive")
        );
    }
}
