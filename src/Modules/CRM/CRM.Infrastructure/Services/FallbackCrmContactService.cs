using Core.Application.Abstractions.Crm;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Safe fallback stub for ICrmContactDirectoryReadService and ICrmContactDirectoryWriteFacade when running
/// CRM in isolated unit testing environments where Contacts is not registered.
/// </summary>
public sealed class FallbackCrmContactService : ICrmContactDirectoryReadService, ICrmContactDirectoryWriteFacade
{
    public Task<CrmContactMaskedSummaryDto?> GetContactSummaryAsync(
        Guid canonicalContactId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<CrmContactMaskedSummaryDto?>(null);
    }

    public Task<IReadOnlyList<CrmContactPointDto>> GetContactPointsAsync(
        Guid canonicalContactId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmContactPointDto>>(
            Array.Empty<CrmContactPointDto>()
        );
    }

    public Task<IReadOnlyList<CrmContactDatedRelationshipDto>> GetContactRelationshipsAsync(
        Guid canonicalContactId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmContactDatedRelationshipDto>>(
            Array.Empty<CrmContactDatedRelationshipDto>()
        );
    }

    public Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        string searchTerm,
        CrmContactDirectoryReadPurpose purpose,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmContactMaskedSummaryDto>>(
            Array.Empty<CrmContactMaskedSummaryDto>()
        );
    }

    public Task<Guid> EnsurePersonContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(Guid.NewGuid());
    }

    public Task<Guid> EnsureOrganizationContactAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(Guid.NewGuid());
    }

    public Task EnsureContactPointAsync(
        Guid canonicalContactId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    )
    {
        return Task.CompletedTask;
    }

    public Task EnsureRelationshipAsync(
        Guid sourceContactId,
        Guid targetContactId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<int, BatchContactEnsureResultItem>> EnsureContactsBatchAsync(
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        IReadOnlyDictionary<int, BatchContactEnsureResultItem> result = items.ToDictionary(
            i => i.RowNumber,
            i => new BatchContactEnsureResultItem(i.RowNumber, Guid.NewGuid(), true)
        );
        return Task.FromResult(result);
    }

    public Task<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>> GetContactSummariesAsync(
        IReadOnlyCollection<Guid> canonicalContactIds,
        CancellationToken cancellationToken = default
    ) => GetContactSummariesBatchAsync(canonicalContactIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>> GetContactSummariesBatchAsync(
        IReadOnlyCollection<Guid> canonicalContactIds,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>>(
            new Dictionary<Guid, CrmContactMaskedSummaryDto>()
        );

    public Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>>
    > GetContactPointsBatchAsync(
        IReadOnlyCollection<Guid> canonicalContactIds,
        CancellationToken cancellationToken = default
    )
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>> result = canonicalContactIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToDictionary(
                id => id,
                _ => (IReadOnlyList<CrmContactPointDto>)Array.Empty<CrmContactPointDto>()
            );
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Guid>> SearchContactIdsAsync(
        string searchTerm,
        string? canonicalContactKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>());

    public Task EnsureContactPointsBatchAsync(
        IReadOnlyList<BatchContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task UpdateContactsBatchAsync(
        IReadOnlyList<BatchContactUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task<CrmContactBatchMatchResult?> ResolveContactIdsBatchAsync(
        string canonicalContactKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<CrmContactBatchMatchResult?>(
            new CrmContactBatchMatchResult(
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            )
        );
}
