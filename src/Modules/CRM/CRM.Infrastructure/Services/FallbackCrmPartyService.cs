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
}
