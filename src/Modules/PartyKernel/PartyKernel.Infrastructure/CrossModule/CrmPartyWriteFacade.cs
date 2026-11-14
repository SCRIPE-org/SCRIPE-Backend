using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.DataExchange;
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
        if (!TryGetTenantId(out var tenantId) || string.IsNullOrWhiteSpace(legalNameEn))
            return Guid.Empty;

        var cleanName = legalNameEn.Trim();
        var loweredName = cleanName.ToLowerInvariant();
        var existing = await _dbContext
            .PartyPeople.Include(p => p.PartyNavigation)
            .FirstOrDefaultAsync(
                p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && (
                        (p.FullName != null && p.FullName.ToLower() == loweredName)
                        || (
                            p.PartyNavigation != null
                            && p.PartyNavigation.DisplayName.ToLower() == loweredName
                        )
                    ),
                cancellationToken
            );

        if (existing != null)
        {
            return existing.PartyId;
        }

        var utcNow = DateTime.UtcNow;
        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = cleanName,
            CreatedAt = utcNow,
            CreatedBy = _currentUser.Id,
        };

        var person = new PartyPerson
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            FullName = cleanName,
            GivenName = cleanName,
            CreatedAt = utcNow,
            CreatedBy = _currentUser.Id,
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
        if (!TryGetTenantId(out var tenantId) || string.IsNullOrWhiteSpace(legalNameEn))
            return Guid.Empty;

        var cleanName = legalNameEn.Trim();
        var loweredName = cleanName.ToLowerInvariant();
        var existing = await _dbContext
            .PartyOrganizations.Include(o => o.PartyNavigation)
            .FirstOrDefaultAsync(
                o =>
                    o.TenantId == tenantId
                    && !o.IsDeleted
                    && (
                        o.LegalName.ToLower() == loweredName
                        || (
                            o.PartyNavigation != null
                            && o.PartyNavigation.DisplayName.ToLower() == loweredName
                        )
                    ),
                cancellationToken
            );

        if (existing != null)
        {
            return existing.PartyId;
        }

        var utcNow = DateTime.UtcNow;
        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Organization,
            DisplayName = cleanName,
            CreatedAt = utcNow,
            CreatedBy = _currentUser.Id,
        };

        var org = new PartyOrganization
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            LegalName = cleanName,
            CreatedAt = utcNow,
            CreatedBy = _currentUser.Id,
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
        if (partyId == Guid.Empty || !TryGetTenantId(out var tenantId) || string.IsNullOrWhiteSpace(value))
            return;

        var cpType = Enum.TryParse<ContactPointType>(kind, true, out var parsedType)
            ? parsedType
            : (value.Contains('@') ? ContactPointType.Email : ContactPointType.Phone);

        var normalizedValue = PartyDataExchangeHelpers.NormalizeContactValue(cpType, value);
        if (normalizedValue is null)
            return;

        // Enforce strict tenant isolation: never attach a ContactPoint to a non-existent or cross-tenant Party.
        var ownsParty = await _dbContext.Parties
            .AsNoTracking()
            .AnyAsync(p => p.Id == partyId && p.TenantId == tenantId && !p.IsDeleted, cancellationToken);
        if (!ownsParty)
            return;

        var candidates = await _dbContext.ContactPoints
            .Where(cp => cp.PartyId == partyId && cp.TenantId == tenantId && !cp.IsDeleted && cp.Type == cpType)
            .ToListAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;
        var comparer = cpType == ContactPointType.Email
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var existing = candidates.FirstOrDefault(cp => string.Equals(cp.Value, normalizedValue, comparer));

        if (existing != null)
        {
            var dirty = false;
            if (isPrimary)
            {
                foreach (var otherPrimary in candidates.Where(cp => cp.IsPrimary && cp.Id != existing.Id))
                {
                    otherPrimary.IsPrimary = false;
                    otherPrimary.ModifiedAt = utcNow;
                    otherPrimary.ModifiedBy = _currentUser.Id;
                    dirty = true;
                }

                if (!existing.IsPrimary)
                {
                    existing.IsPrimary = true;
                    dirty = true;
                }
            }

            if (!string.Equals(existing.Value, normalizedValue, StringComparison.Ordinal))
            {
                existing.Value = normalizedValue;
                dirty = true;
            }

            if (dirty)
            {
                existing.ModifiedAt = utcNow;
                existing.ModifiedBy = _currentUser.Id;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        if (isPrimary)
        {
            foreach (var otherPrimary in candidates.Where(cp => cp.IsPrimary))
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = _currentUser.Id;
            }
        }

        var cp = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            Type = cpType,
            Value = normalizedValue,
            IsPrimary = isPrimary,
            CreatedAt = utcNow,
            CreatedBy = _currentUser.Id,
        };

        _dbContext.ContactPoints.Add(cp);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureRelationshipAsync(
        Guid sourcePartyId,
        Guid targetPartyId,
        string relationshipKind,
        CancellationToken cancellationToken = default
    )
    {
        if (
            sourcePartyId == Guid.Empty
            || targetPartyId == Guid.Empty
            || !TryGetTenantId(out var tenantId)
        )
        {
            return;
        }

        var expectedParties = sourcePartyId == targetPartyId ? 1 : 2;
        var ownedCount = await _dbContext.Parties
            .AsNoTracking()
            .CountAsync(
                p => !p.IsDeleted && p.TenantId == tenantId && (p.Id == sourcePartyId || p.Id == targetPartyId),
                cancellationToken
            );
        if (ownedCount != expectedParties)
            return;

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
            var utcNow = DateTime.UtcNow;
            var rel = new PartyRelationship
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SourcePartyId = sourcePartyId,
                TargetPartyId = targetPartyId,
                RelationshipType = relType,
                ValidFrom = utcNow,
                CreatedAt = utcNow,
                CreatedBy = _currentUser.Id,
            };

            _dbContext.PartyRelationships.Add(rel);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyDictionary<int, BatchPartyEnsureResultItem>> EnsurePartiesBatchAsync(
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken = default
    )
    {
        var results = new Dictionary<int, BatchPartyEnsureResultItem>();
        if (items.Count == 0 || !TryGetTenantId(out var tenantId))
            return results;

        var personNames = items
            .Where(i => i.Kind.Equals("Person", StringComparison.OrdinalIgnoreCase))
            .Select(i => i.LegalNameEn.Trim().ToLowerInvariant())
            .Where(n => n.Length > 0)
            .Distinct()
            .ToList();

        var orgNames = items
            .Where(i => i.Kind.Equals("Organization", StringComparison.OrdinalIgnoreCase))
            .Select(i => i.LegalNameEn.Trim().ToLowerInvariant())
            .Where(n => n.Length > 0)
            .Distinct()
            .ToList();

        var contactValues = items
            .SelectMany(i => new[]
            {
                PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, i.PrimaryEmail)?.ToLowerInvariant(),
                PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Phone, i.PrimaryPhone)?.ToLowerInvariant(),
            })
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct()
            .ToList();

        // Match via bounded <= 200-key queries (Oracle & SQL Server parameter safe, PostgreSQL case-insensitive safe)
        var existingPeopleByName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in personNames.Chunk(200))
        {
            var found = await _dbContext.PartyPeople
                .AsNoTracking()
                .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.FullName != null && chunk.Contains(p.FullName.ToLower()))
                .Select(p => new { p.FullName, p.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
            {
                if (f.FullName is not null)
                    existingPeopleByName.TryAdd(f.FullName, f.PartyId);
            }
        }

        var existingOrgsByName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in orgNames.Chunk(200))
        {
            var found = await _dbContext.PartyOrganizations
                .AsNoTracking()
                .Where(o => o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.LegalName.ToLower()))
                .Select(o => new { o.LegalName, o.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                existingOrgsByName.TryAdd(f.LegalName, f.PartyId);
        }

        var existingPartyByContact = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in contactValues.Chunk(200))
        {
            var found = await _dbContext.ContactPoints
                .AsNoTracking()
                .Where(cp => cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.Value.ToLower()))
                .Select(cp => new { cp.Value, cp.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                existingPartyByContact.TryAdd(f.Value.Trim(), f.PartyId);
        }

        // Preload existing Email/Phone contact points for all matched parties in batched queries (zero N+1)
        var candidateMatchedPartyIds = existingPeopleByName.Values
            .Concat(existingOrgsByName.Values)
            .Concat(existingPartyByContact.Values)
            .Distinct()
            .ToList();

        var trackedContactsByParty = new Dictionary<Guid, List<ContactPoint>>();
        foreach (var partyChunk in candidateMatchedPartyIds.Chunk(200))
        {
            var existingContacts = await _dbContext.ContactPoints
                .Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && partyChunk.Contains(cp.PartyId)
                    && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                )
                .ToListAsync(cancellationToken);

            foreach (var cp in existingContacts)
            {
                if (!trackedContactsByParty.TryGetValue(cp.PartyId, out var list))
                {
                    list = [];
                    trackedContactsByParty[cp.PartyId] = list;
                }
                list.Add(cp);
            }
        }

        var utcNow = DateTime.UtcNow;
        var actorId = _currentUser.Id;

        foreach (var item in items)
        {
            var cleanName = item.LegalNameEn.Trim();
            var normEmail = PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, item.PrimaryEmail);
            var normPhone = PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Phone, item.PrimaryPhone);
            var isPerson = item.Kind.Equals("Person", StringComparison.OrdinalIgnoreCase);

            Guid? matchedPartyId = null;
            if (normEmail is not null && existingPartyByContact.TryGetValue(normEmail, out var byEmail))
                matchedPartyId = byEmail;
            else if (normPhone is not null && existingPartyByContact.TryGetValue(normPhone, out var byPhone))
                matchedPartyId = byPhone;
            else if (isPerson && existingPeopleByName.TryGetValue(cleanName, out var byPersonName))
                matchedPartyId = byPersonName;
            else if (!isPerson && existingOrgsByName.TryGetValue(cleanName, out var byOrgName))
                matchedPartyId = byOrgName;

            var wasCreated = false;
            Guid partyId;

            if (matchedPartyId.HasValue)
            {
                partyId = matchedPartyId.Value;
            }
            else
            {
                partyId = DeterministicGuid.CreateV5(
                    DeterministicGuid.DataExchangeNamespace,
                    $"{tenantId}:{item.Kind}:{item.ReceiptCorrelationKey}:{item.RowNumber}"
                );
                wasCreated = true;

                _dbContext.Parties.Add(
                    new Party
                    {
                        Id = partyId,
                        TenantId = tenantId,
                        Type = isPerson ? PartyType.Person : PartyType.Organization,
                        DisplayName = cleanName,
                        CreatedAt = utcNow,
                        CreatedBy = actorId,
                    }
                );

                if (isPerson)
                {
                    _dbContext.PartyPeople.Add(
                        new PartyPerson
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PartyId = partyId,
                            FullName = cleanName,
                            GivenName = cleanName,
                            CreatedAt = utcNow,
                            CreatedBy = actorId,
                        }
                    );
                    existingPeopleByName.TryAdd(cleanName, partyId);
                }
                else
                {
                    _dbContext.PartyOrganizations.Add(
                        new PartyOrganization
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PartyId = partyId,
                            LegalName = cleanName,
                            CreatedAt = utcNow,
                            CreatedBy = actorId,
                        }
                    );
                    existingOrgsByName.TryAdd(cleanName, partyId);
                }
            }

            if (normEmail is not null && (!existingPartyByContact.TryGetValue(normEmail, out var emailOwnerId) || emailOwnerId == partyId))
            {
                UpsertBatchPrimaryContactPoint(
                    partyId,
                    tenantId,
                    ContactPointType.Email,
                    normEmail,
                    actorId,
                    utcNow,
                    trackedContactsByParty
                );
                existingPartyByContact[normEmail] = partyId;
            }

            if (normPhone is not null && (!existingPartyByContact.TryGetValue(normPhone, out var phoneOwnerId) || phoneOwnerId == partyId))
            {
                UpsertBatchPrimaryContactPoint(
                    partyId,
                    tenantId,
                    ContactPointType.Phone,
                    normPhone,
                    actorId,
                    utcNow,
                    trackedContactsByParty
                );
                existingPartyByContact[normPhone] = partyId;
            }

            results[item.RowNumber] = new BatchPartyEnsureResultItem(item.RowNumber, partyId, wasCreated);
        }

        // Single round trip for the entire chunk; PartyKernelDbContext.SaveChangesAsync auto-syncs search terms
        await _dbContext.SaveChangesAsync(cancellationToken);
        return results;
    }

    private bool TryGetTenantId(out Guid tenantId)
    {
        if (_currentUser.EffectiveTenantId is { } effective && effective != Guid.Empty)
        {
            tenantId = effective;
            return true;
        }

        tenantId = Guid.Empty;
        return false;
    }

    private void UpsertBatchPrimaryContactPoint(
        Guid partyId,
        Guid tenantId,
        ContactPointType type,
        string normalizedValue,
        Guid? actorId,
        DateTime utcNow,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByParty
    )
    {
        if (!trackedContactsByParty.TryGetValue(partyId, out var partyContacts))
        {
            partyContacts = [];
            trackedContactsByParty[partyId] = partyContacts;
        }

        var comparer = type == ContactPointType.Email
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var ofType = partyContacts.Where(c => c.Type == type).ToList();

        var exactMatch = ofType.FirstOrDefault(c => string.Equals(c.Value, normalizedValue, comparer));
        if (exactMatch is not null)
        {
            foreach (var otherPrimary in ofType.Where(c => c.IsPrimary && c.Id != exactMatch.Id))
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = actorId;
            }

            if (!exactMatch.IsPrimary || !string.Equals(exactMatch.Value, normalizedValue, StringComparison.Ordinal))
            {
                exactMatch.Value = normalizedValue;
                exactMatch.IsPrimary = true;
                exactMatch.ModifiedAt = utcNow;
                exactMatch.ModifiedBy = actorId;
            }
            return;
        }

        var existingPrimary = ofType.FirstOrDefault(c => c.IsPrimary);
        if (existingPrimary is not null)
        {
            existingPrimary.Value = normalizedValue;
            existingPrimary.ModifiedAt = utcNow;
            existingPrimary.ModifiedBy = actorId;
            return;
        }

        var created = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            Type = type,
            Value = normalizedValue,
            IsPrimary = true,
            CreatedAt = utcNow,
            CreatedBy = actorId,
        };

        _dbContext.ContactPoints.Add(created);
        partyContacts.Add(created);
    }
}
