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
    private readonly IPartyKernelUnitOfWork _unitOfWork;

    public PartyKernelContract(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyRelationshipRepository relationships,
        IContactPointRepository contactPoints,
        IPartyKernelUnitOfWork unitOfWork)
    {
        _parties = parties;
        _people = people;
        _relationships = relationships;
        _contactPoints = contactPoints;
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

        // 1. Search for existing person by exact name and birth date within tenant (search-before-create reuse)
        var (existingPeople, _) = await _people.GetPagedAsync(1, 20, normalizedName, ct);
        var match = existingPeople.FirstOrDefault(p =>
            p.TenantId == tenantId &&
            string.Equals(p.FullName, normalizedName, StringComparison.OrdinalIgnoreCase) &&
            (!dateOfBirth.HasValue || (p.DateOfBirth.HasValue && DateOnly.FromDateTime(p.DateOfBirth.Value) == dateOfBirth.Value)));

        if (match != null)
        {
            return match.PartyId;
        }

        // 2. Create canonical Party and PartyPerson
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

        await _unitOfWork.SaveChangesAsync(ct);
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

        // Check if relationship already exists
        var (existingRels, _) = await _relationships.GetPagedAsync(tenantId, 1, 50, null, guardianPartyId, ct);
        var existing = existingRels.FirstOrDefault(r =>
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
        await _unitOfWork.SaveChangesAsync(ct);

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
