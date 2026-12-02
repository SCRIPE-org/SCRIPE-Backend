using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Abstractions;

/// <summary>
/// Party-owned adapter for the shared entity picker. The caller supplies the exact visibility
/// flags derived from target-resource FLS; persistence applies those flags and the registry-resolved
/// tenant scope before matching, counting, paging, or resolving a label.
/// </summary>
public interface IPartyEntityLookupReader
{
    Task<PagedResult<EntityLookupRow>> SearchAsync(
        PartyType type,
        EntityLookupRequest request,
        EntityLookupScope scope,
        PartyLookupFieldVisibility visibility,
        CancellationToken ct = default
    );

    Task<EntityLookupRow?> ResolveAsync(
        PartyType type,
        Guid profileId,
        EntityLookupScope scope,
        PartyLookupFieldVisibility visibility,
        CancellationToken ct = default
    );

    /// <summary>Indexes one bounded batch of pre-existing Party names without rewriting Party rows.</summary>
    Task<int> BackfillAsync(int batchSize, CancellationToken ct = default);

    /// <summary>Resolves a batch of natural keys to coherent party lookup rows within tenant scope.</summary>
    Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        PartyType type,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        PartyLookupFieldVisibility visibility,
        CancellationToken ct = default
    );
}

/// <summary>Only fields explicitly permitted by the current actor's target-resource FLS are usable.</summary>
public sealed record PartyLookupFieldVisibility(
    bool DisplayName,
    bool FullName,
    bool FirstName,
    bool LastName,
    bool GivenName,
    bool MiddleNames,
    bool FamilyName,
    bool LegalName,
    bool IsActive
)
{
    public bool HasPersonLabel =>
        DisplayName || FullName || FirstName || LastName || GivenName || MiddleNames || FamilyName;
    public bool HasOrganizationLabel => DisplayName || LegalName;
}
