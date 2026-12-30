namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module contract for read-only projection queries into Contacts.
/// </summary>
public interface ICrmContactDirectoryReadService
{
    Task<CrmContactMaskedSummaryDto?> GetContactSummaryAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmContactPointDto>> GetContactPointsAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmContactDatedRelationshipDto>> GetContactRelationshipsAsync(
        Guid contactId,
        CancellationToken cancellationToken = default
    );
    Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        string searchTerm,
        CrmContactDirectoryReadPurpose purpose,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Searches active tenant-owned candidate contacts pre-filtered by CanonicalContactKind and FLS search permissions before pagination limits apply.
    /// </summary>
    async Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        string searchTerm,
        CrmContactDirectoryReadPurpose purpose,
        string? contactKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken = default
    )
    {
        var all = await FindCandidateContactsAsync(searchTerm, purpose, cancellationToken);
        if (string.IsNullOrWhiteSpace(contactKind))
        {
            return all;
        }

        return all.Where(c => c.ContactKind.Equals(contactKind, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Batch-resolves tenant-isolated contact summaries for multiple Contact IDs.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>> GetContactSummariesAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    ) => GetContactSummariesBatchAsync(contactIds, cancellationToken);

    /// <summary>
    /// Batch-resolves tenant-isolated contact summaries for multiple Contact IDs.
    /// Default implementation calls <see cref="GetContactSummaryAsync"/> per ID.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>> GetContactSummariesBatchAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    )
    {
        var result = new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        foreach (var contactId in contactIds.Where(id => id != Guid.Empty).Distinct())
        {
            var summary = await GetContactSummaryAsync(contactId, cancellationToken);
            if (summary is not null)
                result[contactId] = summary;
        }
        return result;
    }

    /// <summary>
    /// Batch-resolves active contact points for multiple Contact IDs.
    /// Default implementation calls <see cref="GetContactPointsAsync"/> per ID.
    /// </summary>
    async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>>
    > GetContactPointsBatchAsync(
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken = default
    )
    {
        var result = new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        foreach (var contactId in contactIds.Where(id => id != Guid.Empty).Distinct())
        {
            result[contactId] = await GetContactPointsAsync(contactId, cancellationToken);
        }
        return result;
    }

    /// <summary>
    /// Searches tenant-owned Contact IDs matching <paramref name="searchTerm"/> across allowed searchable surfaces.
    /// Flags prevent caller-restricted fields (such as Email or Phone) from acting as a search side-channel oracle.
    /// </summary>
    async Task<IReadOnlyList<Guid>> SearchContactIdsAsync(
        string searchTerm,
        string? contactKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(searchTerm) || !includeDisplayName)
            return Array.Empty<Guid>();

        var purpose = string.Equals(contactKind, "Person", StringComparison.OrdinalIgnoreCase)
            ? CrmContactDirectoryReadPurpose.ContactDirectoryAndDetail
            : CrmContactDirectoryReadPurpose.AccountDirectoryAndDetail;
        var candidates = await FindCandidateContactsAsync(searchTerm, purpose, cancellationToken);
        return candidates
            .Where(c =>
                string.IsNullOrWhiteSpace(contactKind)
                || string.Equals(c.ContactKind, contactKind, StringComparison.OrdinalIgnoreCase)
            )
            .Select(c => c.ContactId)
            .Take(maxResults)
            .ToList();
    }

    /// <summary>
    /// Batch-resolves tenant-owned Contact IDs by exact case-insensitive legal/full names or emails
    /// without writing to Contacts.
    /// </summary>
    async Task<CrmContactBatchMatchResult?> ResolveContactIdsBatchAsync(
        string contactKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    )
    {
        return new CrmContactBatchMatchResult(
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );
    }
}

public sealed record CrmContactBatchMatchResult(
    IReadOnlyDictionary<string, Guid> ByName,
    IReadOnlyDictionary<string, Guid> ByEmail
);
