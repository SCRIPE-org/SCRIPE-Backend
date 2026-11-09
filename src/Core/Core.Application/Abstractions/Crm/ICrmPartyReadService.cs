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
}
