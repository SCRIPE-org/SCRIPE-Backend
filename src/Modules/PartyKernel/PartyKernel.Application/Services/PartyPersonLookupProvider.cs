using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Services;

/// <summary>Safe shared-picker adapter for Person identities.</summary>
public sealed class PartyPersonLookupProvider(
    IPartyEntityLookupReader reader,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string PartyPersonKey = "party.person";

    public IReadOnlyList<string> HandledKeys { get; } = [PartyPersonKey];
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
                PartyPersonKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var visibility = await GetVisibilityAsync(ct);
        return await reader.SearchAsync(PartyType.Person, request, scope, visibility, ct);
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (!string.Equals(entityTypeKey, PartyPersonKey, StringComparison.OrdinalIgnoreCase))
            return null;

        var visibility = await GetVisibilityAsync(ct);
        return await reader.ResolveAsync(PartyType.Person, entityId, scope, visibility, ct);
    }

    private async Task<PartyLookupFieldVisibility> GetVisibilityAsync(CancellationToken ct)
    {
        var partyFields = await restrictedFields.GetRestrictedFieldsAsync("parties", ct);
        var personFields = await restrictedFields.GetRestrictedFieldsAsync("party-people", ct);
        return new PartyLookupFieldVisibility(
            DisplayName: !partyFields.Contains("DisplayName"),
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
