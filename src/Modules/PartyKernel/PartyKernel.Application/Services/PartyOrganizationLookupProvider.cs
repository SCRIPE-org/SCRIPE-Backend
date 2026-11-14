using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Services;

/// <summary>Safe shared-picker adapter for Organization identities; TaxId is never projected or searched.</summary>
public sealed class PartyOrganizationLookupProvider(
    IPartyEntityLookupReader reader,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string PartyOrganizationKey = "party.organization";

    public IReadOnlyList<string> HandledKeys { get; } = [PartyOrganizationKey];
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
                PartyOrganizationKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var visibility = await GetVisibilityAsync(ct);
        return await reader.SearchAsync(PartyType.Organization, request, scope, visibility, ct);
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (!string.Equals(entityTypeKey, PartyOrganizationKey, StringComparison.OrdinalIgnoreCase))
            return null;

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveAsync(PartyType.Organization, entityId, scope, visibility, ct);
    }

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (
            !string.Equals(
                entityTypeKey,
                PartyOrganizationKey,
                StringComparison.OrdinalIgnoreCase
            )
            || naturalKeys.Count == 0
        )
        {
            return new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        }

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveByNaturalKeysBatchAsync(
            PartyType.Organization,
            naturalKeys,
            scope,
            visibility,
            ct
        );
    }

    private async Task<PartyLookupFieldVisibility> GetVisibilityAsync(CancellationToken ct)
    {
        var partyFields = await restrictedFields.GetRestrictedFieldsAsync("parties", ct);
        var organizationFields = await restrictedFields.GetRestrictedFieldsAsync(
            "party-organizations",
            ct
        );
        return new PartyLookupFieldVisibility(
            DisplayName: !partyFields.Contains("DisplayName"),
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
