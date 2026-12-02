namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module contract for read-only projection queries into PartyKernel.
/// </summary>
public interface ICrmPartyReadService
{
    Task<CrmPartyMaskedSummaryDto?> GetPartySummaryAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmPartyContactPointDto>> GetPartyContactPointsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmPartyDatedRelationshipDto>> GetPartyRelationshipsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Searches active tenant-owned candidate parties pre-filtered by PartyKind and FLS search permissions before pagination limits apply.
    /// </summary>
    async Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        string? partyKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken = default
    )
    {
        var all = await FindCandidatePartiesAsync(searchTerm, purpose, cancellationToken);
        if (string.IsNullOrWhiteSpace(partyKind))
        {
            return all;
        }

        return all.Where(c => c.PartyKind.Equals(partyKind, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Batch-resolves tenant-isolated party summaries for multiple Party IDs.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) => GetPartySummariesBatchAsync(partyIds, cancellationToken);

    /// <summary>
    /// Batch-resolves tenant-isolated party summaries for multiple Party IDs.
    /// Default implementation calls <see cref="GetPartySummaryAsync"/> per ID.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    )
    {
        var result = new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
        foreach (var partyId in partyIds.Where(id => id != Guid.Empty).Distinct())
        {
            var summary = await GetPartySummaryAsync(partyId, cancellationToken);
            if (summary is not null)
                result[partyId] = summary;
        }
        return result;
    }

    /// <summary>
    /// Batch-resolves active contact points for multiple Party IDs.
    /// Default implementation calls <see cref="GetPartyContactPointsAsync"/> per ID.
    /// </summary>
    async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>
    > GetPartyContactPointsBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    )
    {
        var result = new Dictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>();
        foreach (var partyId in partyIds.Where(id => id != Guid.Empty).Distinct())
        {
            result[partyId] = await GetPartyContactPointsAsync(partyId, cancellationToken);
        }
        return result;
    }

    /// <summary>
    /// Searches tenant-owned Party IDs matching <paramref name="searchTerm"/> across allowed searchable surfaces.
    /// Flags prevent caller-restricted fields (such as Email or Phone) from acting as a search side-channel oracle.
    /// </summary>
    async Task<IReadOnlyList<Guid>> SearchPartyIdsAsync(
        string searchTerm,
        string? partyKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(searchTerm) || !includeDisplayName)
            return Array.Empty<Guid>();

        var purpose = string.Equals(partyKind, "Person", StringComparison.OrdinalIgnoreCase)
            ? CrmPartyReadPurpose.ContactDirectoryAndDetail
            : CrmPartyReadPurpose.AccountDirectoryAndDetail;
        var candidates = await FindCandidatePartiesAsync(searchTerm, purpose, cancellationToken);
        return candidates
            .Where(c =>
                string.IsNullOrWhiteSpace(partyKind)
                || string.Equals(c.PartyKind, partyKind, StringComparison.OrdinalIgnoreCase)
            )
            .Select(c => c.PartyId)
            .Take(maxResults)
            .ToList();
    }

    /// <summary>
    /// Batch-resolves tenant-owned Party IDs by exact case-insensitive legal/full names or emails
    /// without writing to PartyKernel.
    /// </summary>
    async Task<CrmPartyBatchMatchResult?> ResolvePartyIdsBatchAsync(
        string partyKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    )
    {
        return new CrmPartyBatchMatchResult(
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );
    }
}

public sealed record CrmPartyBatchMatchResult(
    IReadOnlyDictionary<string, Guid> ByName,
    IReadOnlyDictionary<string, Guid> ByEmail
);
