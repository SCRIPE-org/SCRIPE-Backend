using Core.Application.Abstractions.Crm;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Safe fallback stub for ICrmPartyReadService and ICrmPartyWriteFacade when running
/// CRM in isolated unit testing environments where PartyKernel is not registered.
/// </summary>
public sealed class FallbackCrmPartyService : ICrmPartyReadService, ICrmPartyWriteFacade
{
    public Task<CrmPartyMaskedSummaryDto?> GetPartySummaryAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<CrmPartyMaskedSummaryDto?>(null);
    }

    public Task<IReadOnlyList<CrmPartyContactPointDto>> GetPartyContactPointsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmPartyContactPointDto>>(
            Array.Empty<CrmPartyContactPointDto>()
        );
    }

    public Task<IReadOnlyList<CrmPartyDatedRelationshipDto>> GetPartyRelationshipsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmPartyDatedRelationshipDto>>(
            Array.Empty<CrmPartyDatedRelationshipDto>()
        );
    }

    public Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult<IReadOnlyList<CrmPartyMaskedSummaryDto>>(
            Array.Empty<CrmPartyMaskedSummaryDto>()
        );
    }

    public Task<Guid> EnsurePersonPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(Guid.NewGuid());
    }

    public Task<Guid> EnsureOrganizationPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(Guid.NewGuid());
    }

    public Task EnsureContactPointAsync(
        Guid partyId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    )
    {
        return Task.CompletedTask;
    }

    public Task EnsureRelationshipAsync(
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<int, BatchPartyEnsureResultItem>> EnsurePartiesBatchAsync(
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        IReadOnlyDictionary<int, BatchPartyEnsureResultItem> result = items.ToDictionary(
            i => i.RowNumber,
            i => new BatchPartyEnsureResultItem(i.RowNumber, Guid.NewGuid(), true)
        );
        return Task.FromResult(result);
    }

    public Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) => GetPartySummariesBatchAsync(partyIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>>(
            new Dictionary<Guid, CrmPartyMaskedSummaryDto>()
        );

    public Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>
    > GetPartyContactPointsBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    )
    {
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>> result = partyIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToDictionary(
                id => id,
                _ => (IReadOnlyList<CrmPartyContactPointDto>)Array.Empty<CrmPartyContactPointDto>()
            );
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Guid>> SearchPartyIdsAsync(
        string searchTerm,
        string? partyKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>());

    public Task EnsureContactPointsBatchAsync(
        IReadOnlyList<BatchPartyContactPointRequestItem> items,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task UpdatePartiesBatchAsync(
        IReadOnlyList<BatchPartyUpdateRequestItem> items,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task<CrmPartyBatchMatchResult?> ResolvePartyIdsBatchAsync(
        string partyKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<CrmPartyBatchMatchResult?>(
            new CrmPartyBatchMatchResult(
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            )
        );
}
