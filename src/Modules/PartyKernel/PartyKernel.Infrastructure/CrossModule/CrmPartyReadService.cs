using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.CrossModule;

/// <summary>
/// Cross-module read service providing tenant-isolated projections of PartyKernel entities to CRM.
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

    public async Task<CrmPartyMaskedSummaryDto?> GetPartySummaryAsync(
        Guid partyId,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var party = await _dbContext
            .Parties.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Id == partyId && p.TenantId == tenantId && !p.IsDeleted,
                cancellationToken
            );

        if (party is null)
            return null;

        string legalNameEn = party.DisplayName;
        string partyKind = party.Type.ToString();

        if (party.Type == PartyType.Organization)
        {
            var org = await _dbContext
                .PartyOrganizations.AsNoTracking()
                .FirstOrDefaultAsync(
                    o => o.PartyId == partyId && o.TenantId == tenantId && !o.IsDeleted,
                    cancellationToken
                );
            if (org is not null && !string.IsNullOrWhiteSpace(org.LegalName))
            {
                legalNameEn = org.LegalName;
            }
        }
        else
        {
            var person = await _dbContext
                .PartyPeople.AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.PartyId == partyId && p.TenantId == tenantId && !p.IsDeleted,
                    cancellationToken
                );
            if (person is not null)
            {
                legalNameEn = person.FullName ?? person.GivenName ?? party.DisplayName;
            }
        }

        return new CrmPartyMaskedSummaryDto(
            party.Id,
            legalNameEn,
            null,
            partyKind,
            !party.IsDeleted
        );
    }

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

    public async Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        string searchTerm,
        CrmPartyReadPurpose purpose,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var baseQuery = _dbContext
            .Parties.AsNoTracking()
            .Where(p => p.TenantId == tenantId && !p.IsDeleted);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            baseQuery = baseQuery.Where(p => EF.Functions.Like(p.DisplayName, $"%{term}%"));
        }

        var parties = await baseQuery
            .OrderBy(p => p.DisplayName)
            .Take(50)
            .ToListAsync(cancellationToken);

        return parties
            .Select(party => new CrmPartyMaskedSummaryDto(
                party.Id,
                party.DisplayName,
                null,
                party.Type.ToString(),
                !party.IsDeleted
            ))
            .ToList();
    }
}
