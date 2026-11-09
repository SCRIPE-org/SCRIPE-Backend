using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.CrossModule;

/// <summary>
/// Cross-module write facade providing idempotent entity synchronization into PartyKernel from CRM.
/// </summary>
public sealed class CrmPartyWriteFacade : ICrmPartyWriteFacade
{
    private readonly PartyKernelDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public CrmPartyWriteFacade(PartyKernelDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<Guid> EnsurePersonPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var existing = await _dbContext
            .PartyPeople.Include(p => p.PartyNavigation)
            .FirstOrDefaultAsync(
                p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && (
                        p.FullName == legalNameEn
                        || (
                            p.PartyNavigation != null
                            && p.PartyNavigation.DisplayName == legalNameEn
                        )
                    ),
                cancellationToken
            );

        if (existing != null)
        {
            return existing.PartyId;
        }

        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = legalNameEn,
        };

        var person = new PartyPerson
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            FullName = legalNameEn,
            GivenName = legalNameEn,
        };

        _dbContext.Parties.Add(party);
        _dbContext.PartyPeople.Add(person);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return partyId;
    }

    public async Task<Guid> EnsureOrganizationPartyAsync(
        string legalNameEn,
        string? legalNameAr,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var existing = await _dbContext
            .PartyOrganizations.Include(o => o.PartyNavigation)
            .FirstOrDefaultAsync(
                o =>
                    o.TenantId == tenantId
                    && !o.IsDeleted
                    && (
                        o.LegalName == legalNameEn
                        || (
                            o.PartyNavigation != null
                            && o.PartyNavigation.DisplayName == legalNameEn
                        )
                    ),
                cancellationToken
            );

        if (existing != null)
        {
            return existing.PartyId;
        }

        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Organization,
            DisplayName = legalNameEn,
        };

        var org = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            LegalName = legalNameEn,
        };

        _dbContext.Parties.Add(party);
        _dbContext.PartyOrganizations.Add(org);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return partyId;
    }

    public async Task EnsureContactPointAsync(
        Guid partyId,
        string kind,
        string value,
        bool isPrimary,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var cpType = Enum.TryParse<ContactPointType>(kind, true, out var parsedType)
            ? parsedType
            : (value.Contains('@') ? ContactPointType.Email : ContactPointType.Phone);

        var existing = await _dbContext.ContactPoints.FirstOrDefaultAsync(
            cp =>
                cp.PartyId == partyId
                && cp.TenantId == tenantId
                && !cp.IsDeleted
                && cp.Value == value,
            cancellationToken
        );

        if (existing == null)
        {
            var cp = new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
                Type = cpType,
                Value = value,
                IsPrimary = isPrimary,
            };

            _dbContext.ContactPoints.Add(cp);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task EnsureRelationshipAsync(
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var relType = Enum.TryParse<PartyRelationshipType>(
            relationshipKind,
            true,
            out var parsedRel
        )
            ? parsedRel
            : PartyRelationshipType.PrimaryContact;

        var existing = await _dbContext.PartyRelationships.FirstOrDefaultAsync(
            r =>
                r.SourcePartyId == sourcePartyId
                && r.TargetPartyId == targetPartyId
                && r.RelationshipType == relType
                && r.TenantId == tenantId
                && !r.IsDeleted,
            cancellationToken
        );

        if (existing == null)
        {
            var rel = new PartyRelationship
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SourcePartyId = sourcePartyId,
                TargetPartyId = targetPartyId,
                RelationshipType = relType,
                ValidFrom = DateTime.UtcNow,
            };

            _dbContext.PartyRelationships.Add(rel);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
