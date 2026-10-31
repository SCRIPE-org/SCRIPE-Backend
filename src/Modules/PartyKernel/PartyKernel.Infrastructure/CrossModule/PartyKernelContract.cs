using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Infrastructure.CrossModule;

/// <summary>
/// Sovereign implementation of IPartyKernelContract in PartyKernel.Infrastructure.
/// Enforces PartyKernel master ownership for People, Parties, and Relationships.
/// </summary>
public sealed class PartyKernelContract : IPartyKernelContract
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyRelationshipRepository _relationships;
    private readonly IContactPointRepository _contactPoints;
    private readonly IPartyPersonCreateReceiptRepository _receipts;
    private readonly IPartyKernelUnitOfWork _unitOfWork;

    public PartyKernelContract(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyRelationshipRepository relationships,
        IContactPointRepository contactPoints,
        IPartyPersonCreateReceiptRepository receipts,
        IPartyKernelUnitOfWork unitOfWork)
    {
        _parties = parties;
        _people = people;
        _relationships = relationships;
        _contactPoints = contactPoints;
        _receipts = receipts;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> GetOrCreatePersonPartyAsync(
        Guid tenantId,
        string fullName,
        string? givenName,
        string? familyName,
        DateOnly? dateOfBirth,
        bool isMinor,
        string? phone = null,
        string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "A valid tenant context is required.");
        }

        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Error.Validation(ErrorCodes.Required, "Full name is required.");
        }

        var normalizedName = fullName.Trim();
        var keyHash = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey.Trim())));

        // 1. Idempotency receipt check (durable tenant-scoped deduplication)
        if (keyHash != null)
        {
            var existingReceipt = await _receipts.FindAsync(tenantId, keyHash, ct);
            if (existingReceipt != null)
            {
                return existingReceipt.PartyId;
            }
        }

        // 2. Search-before-create: search by phone contact point if provided
        if (!string.IsNullOrWhiteSpace(phone))
        {
            var normalizedPhone = phone.Trim();
            var (contactMatches, _) = await _contactPoints.GetPagedAsync(1, 20, normalizedPhone, ct);
            var phoneMatch = contactMatches.FirstOrDefault(c =>
                c.TenantId == tenantId &&
                c.Type == ContactPointType.Phone &&
                string.Equals(c.Value, normalizedPhone, StringComparison.OrdinalIgnoreCase));

            if (phoneMatch != null)
            {
                return phoneMatch.PartyId;
            }
        }

        // 3. Search-before-create: search for existing person by exact name and birth date within tenant
        var (existingPeople, _) = await _people.GetPagedAsync(1, 100, normalizedName, ct);
        var match = existingPeople.FirstOrDefault(p =>
            p.TenantId == tenantId &&
            string.Equals(p.FullName, normalizedName, StringComparison.OrdinalIgnoreCase) &&
            (!dateOfBirth.HasValue || (p.DateOfBirth.HasValue && DateOnly.FromDateTime(p.DateOfBirth.Value) == dateOfBirth.Value)));

        if (match != null)
        {
            return match.PartyId;
        }

        // 4. Create canonical Party, PartyPerson, and optional ContactPoint
        var partyId = Guid.NewGuid();
        var party = new Party
        {
            Id = partyId,
            TenantId = tenantId,
            Type = PartyType.Person,
            DisplayName = normalizedName
        };

        var person = new PartyPerson
        {
            TenantId = tenantId,
            PartyId = partyId,
            FullName = normalizedName,
            GivenName = string.IsNullOrWhiteSpace(givenName) ? null : givenName.Trim(),
            FamilyName = string.IsNullOrWhiteSpace(familyName) ? null : familyName.Trim(),
            DateOfBirth = dateOfBirth.HasValue
                ? DateTime.SpecifyKind(dateOfBirth.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc)
                : null,
            IsMinor = isMinor
        };

        await _parties.AddAsync(party, ct);
        await _people.AddAsync(person, ct);

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var contactPoint = new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PartyId = partyId,
                Type = ContactPointType.Phone,
                Value = phone.Trim(),
                IsPrimary = true
            };
            await _contactPoints.AddAsync(contactPoint, ct);
        }

        if (keyHash != null)
        {
            var requestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{tenantId}:{normalizedName}:{dateOfBirth}")));
            await _receipts.AddAsync(new PartyPersonCreateReceipt
            {
                TenantId = tenantId,
                KeyHash = keyHash,
                RequestHash = requestHash,
                PartyId = partyId
            }, ct);
        }

        try
        {
            await _unitOfWork.SavePartyCreateChangesAsync(ct);
        }
        catch (Exception)
        {
            if (keyHash != null && !ct.IsCancellationRequested)
            {
                var winner = await _receipts.FindAsync(tenantId, keyHash, CancellationToken.None);
                if (winner != null)
                {
                    return winner.PartyId;
                }
            }
            throw;
        }

        return partyId;
    }

    public async Task<Result<CanonicalGuardianLinkDto>> EnsureGuardianRelationshipAsync(
        Guid tenantId,
        Guid guardianPartyId,
        Guid childPartyId,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || guardianPartyId == Guid.Empty || childPartyId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.Required, "TenantId, GuardianPartyId, and ChildPartyId are required.");
        }

        if (guardianPartyId == childPartyId)
        {
            return Error.Validation("InvalidRelationship", "Guardian PartyId and Child PartyId cannot be identical.");
        }

        // Verify guardian party exists in tenant
        var guardianParty = await _parties.GetByIdAsync(guardianPartyId, ct);
        if (guardianParty == null || guardianParty.TenantId != tenantId)
        {
            return Error.NotFound("GuardianNotFound", $"Guardian party {guardianPartyId} does not exist in this tenant.");
        }

        // Verify child party exists in tenant
        var childParty = await _parties.GetByIdAsync(childPartyId, ct);
        if (childParty == null || childParty.TenantId != tenantId)
        {
            return Error.NotFound("ChildNotFound", $"Child party {childPartyId} does not exist in this tenant.");
        }

        // Check if relationship already exists
        var (existingRels, _) = await _relationships.GetPagedAsync(tenantId, 1, 100, null, guardianPartyId, ct);
        var existing = existingRels.FirstOrDefault(r =>
            r.TenantId == tenantId &&
            r.SourcePartyId == guardianPartyId &&
            r.TargetPartyId == childPartyId &&
            r.RelationshipType == PartyRelationshipType.Guardian &&
            r.ValidTo == null);

        if (existing != null)
        {
            return new CanonicalGuardianLinkDto(existing.Id, guardianPartyId, childPartyId, "Guardian");
        }

        var relationship = new PartyRelationship
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SourcePartyId = guardianPartyId,
            TargetPartyId = childPartyId,
            RelationshipType = PartyRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow,
            ValidTo = null
        };

        await _relationships.AddAsync(relationship, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Concurrent race check: verify if another thread committed the relationship
            var (retryRels, _) = await _relationships.GetPagedAsync(tenantId, 1, 100, null, guardianPartyId, CancellationToken.None);
            var created = retryRels.FirstOrDefault(r =>
                r.TenantId == tenantId &&
                r.SourcePartyId == guardianPartyId &&
                r.TargetPartyId == childPartyId &&
                r.RelationshipType == PartyRelationshipType.Guardian &&
                r.ValidTo == null);

            if (created != null)
            {
                return new CanonicalGuardianLinkDto(created.Id, guardianPartyId, childPartyId, "Guardian");
            }

            return Error.Conflict("GuardianRelationshipConflict", $"Failed to persist guardian relationship: {ex.Message}");
        }

        return new CanonicalGuardianLinkDto(relationship.Id, guardianPartyId, childPartyId, "Guardian");
    }

    public async Task<Result<CanonicalPartyPersonDto?>> GetPersonByPartyIdAsync(
        Guid tenantId,
        Guid partyId,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || partyId == Guid.Empty)
        {
            return Result.Success<CanonicalPartyPersonDto?>(null);
        }

        var party = await _parties.GetByIdAsync(partyId, ct);
        if (party == null || party.TenantId != tenantId)
        {
            return Result.Success<CanonicalPartyPersonDto?>(null);
        }

        var person = await _people.GetByPartyIdAsync(partyId, ct);
        if (person == null)
        {
            return Result.Success<CanonicalPartyPersonDto?>(null);
        }

        var dto = new CanonicalPartyPersonDto(
            party.Id,
            party.TenantId.GetValueOrDefault(),
            person.FullName,
            person.GivenName,
            person.FamilyName,
            person.DateOfBirth.HasValue ? DateOnly.FromDateTime(person.DateOfBirth.Value) : null,
            person.IsMinor,
            null,
            party.DisplayName
        );

        return Result.Success<CanonicalPartyPersonDto?>(dto);
    }

    public async Task<Result<IReadOnlyList<CanonicalPartyPersonDto>>> SearchPeopleAsync(
        Guid tenantId,
        string search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
        {
            IReadOnlyList<CanonicalPartyPersonDto> empty = Array.Empty<CanonicalPartyPersonDto>();
            return Result.Success(empty);
        }

        var (items, _) = await _people.GetPagedAsync(page, pageSize, search, ct);
        var dtos = items
            .Where(p => p.TenantId == tenantId)
            .Select(p => new CanonicalPartyPersonDto(
                p.PartyId,
                p.TenantId.GetValueOrDefault(),
                p.FullName,
                p.GivenName,
                p.FamilyName,
                p.DateOfBirth.HasValue ? DateOnly.FromDateTime(p.DateOfBirth.Value) : null,
                p.IsMinor,
                null,
                p.FullName
            ))
            .ToList();

        IReadOnlyList<CanonicalPartyPersonDto> result = dtos;
        return Result.Success(result);
    }
}
