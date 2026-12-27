using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Abstractions;

/// <summary>
/// Contact-owned adapter for the shared entity picker. The caller supplies the exact visibility
/// flags derived from target-resource FLS; persistence applies those flags and the registry-resolved
/// tenant scope before matching, counting, paging, or resolving a label.
/// </summary>
public interface IContactEntityLookupReader
{
    Task<PagedResult<EntityLookupRow>> SearchAsync(
        ContactType type,
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    );

    Task<EntityLookupRow?> ResolveAsync(
        ContactType type,
        Guid profileId,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    );

    /// <summary>Indexes one bounded batch of pre-existing Contact names without rewriting Contact rows.</summary>
    Task<int> BackfillAsync(int batchSize, CancellationToken ct = default);

    /// <summary>Resolves a batch of natural keys to coherent contact lookup rows within tenant scope.</summary>
    Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        ContactType type,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    );
}

/// <summary>Only fields explicitly permitted by the current actor's target-resource FLS are usable.</summary>
public sealed record ContactLookupFieldVisibility(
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
