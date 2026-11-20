using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Cross-module read service providing tenant-isolated projections of PartyKernel entities.
/// Delegates search, natural-key resolution, and batch hydration to focused helper engines.
/// </summary>
public sealed class CrmPartyReadService : ICrmPartyReadService
{
    private readonly PartyKernelDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public CrmPartyReadService(PartyKernelDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public Task<CrmPartyMaskedSummaryDto?> GetPartySummaryAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    ) =>
        PartySummaryBatchHydrator.GetPartySummaryAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            partyId,
            cancellationToken
        );

    public async Task<IReadOnlyList<CrmPartyContactPointDto>> GetPartyContactPointsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var contactPoints = await _dbContext
            .ContactPoints.AsNoTracking()
            .Where(cp => cp.PartyId == partyId && cp.TenantId == tenantId && !cp.IsDeleted)
            .ToListAsync(cancellationToken);

        return contactPoints
            .Select(cp => new CrmPartyContactPointDto(
                cp.Id,
                cp.PartyId,
                cp.Type.ToString(),
                cp.Value,
                cp.IsPrimary,
                true
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<CrmPartyDatedRelationshipDto>> GetPartyRelationshipsAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var relationships = await _dbContext
            .PartyRelationships.AsNoTracking()
            .Where(r =>
                (r.SourcePartyId == partyId || r.TargetPartyId == partyId)
                && r.TenantId == tenantId
                && !r.IsDeleted
            )
            .ToListAsync(cancellationToken);

        return relationships
            .Select(r => new CrmPartyDatedRelationshipDto(
                r.Id,
                r.SourcePartyId,
                r.TargetPartyId,
                r.RelationshipType.ToString(),
                r.ValidFrom,
                r.ValidTo
            ))
            .ToList();
    }

    public Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        CancellationToken cancellationToken = default
    ) => FindCandidatePartiesAsync(searchTerm, purpose, null, true, true, cancellationToken);

    public async Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        string? partyKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Array.Empty<CrmPartyMaskedSummaryDto>();

        return await PartyCandidateSearchEngine.FindCandidatePartiesAsync(
            _dbContext,
            tenantId.Value,
            searchTerm,
            partyKind,
            includeEmail,
            includePhone,
            cancellationToken
        );
    }

    public Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) => GetPartySummariesBatchAsync(partyIds, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>> GetPartySummariesBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) =>
        PartySummaryBatchHydrator.GetPartySummariesBatchAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            partyIds,
            cancellationToken
        );

    public Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>
    > GetPartyContactPointsBatchAsync(
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken = default
    ) =>
        PartySummaryBatchHydrator.GetPartyContactPointsBatchAsync(
            _dbContext,
            _currentUser.EffectiveTenantId,
            partyIds,
            cancellationToken
        );

    public async Task<IReadOnlyList<Guid>> SearchPartyIdsAsync(
        string searchTerm,
        string? partyKind = null,
        bool includeDisplayName = true,
        bool includeEmail = true,
        bool includePhone = true,
        int maxResults = 5000,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Array.Empty<Guid>();

        return await PartyCandidateSearchEngine.SearchPartyIdsAsync(
            _dbContext,
            tenantId.Value,
            searchTerm,
            partyKind,
            includeDisplayName,
            includeEmail,
            includePhone,
            maxResults,
            cancellationToken
        );
    }

    public async Task<CrmPartyBatchMatchResult?> ResolvePartyIdsBatchAsync(
        string partyKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return new CrmPartyBatchMatchResult(
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            );
        }

        return await PartyNaturalKeyBatchResolver.ResolvePartyIdsBatchAsync(
            _dbContext,
            tenantId.Value,
            partyKind,
            names,
            emails,
            cancellationToken
        );
    }
}
