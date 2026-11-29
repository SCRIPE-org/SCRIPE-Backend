using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Services;

public sealed partial class PartyKernelContract
{
    public async Task<Result<CanonicalGuardianLinkDto>> EnsureGuardianRelationshipAsync(
        Guid tenantId,
        Guid guardianPartyId,
        Guid childPartyId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || guardianPartyId == Guid.Empty || childPartyId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.Required,
                "TenantId, GuardianPartyId, and ChildPartyId are required."
            );
        }

        if (guardianPartyId == childPartyId)
        {
            return Error.Validation(
                "InvalidRelationship",
                "Guardian PartyId and Child PartyId cannot be identical."
            );
        }

        // Verify guardian party exists in tenant
        var guardianParty = await _parties.GetByIdAsync(guardianPartyId, ct);
        if (guardianParty == null || guardianParty.TenantId != tenantId)
        {
            return Error.NotFound(
                "GuardianNotFound",
                $"Guardian party {guardianPartyId} does not exist in this tenant."
            );
        }

        // Verify child party exists in tenant
        var childParty = await _parties.GetByIdAsync(childPartyId, ct);
        if (childParty == null || childParty.TenantId != tenantId)
        {
            return Error.NotFound(
                "ChildNotFound",
                $"Child party {childPartyId} does not exist in this tenant."
            );
        }

        // Check if relationship already exists
        var (existingRels, _) = await _relationships.GetPagedAsync(
            tenantId,
            1,
            100,
            null,
            guardianPartyId,
            ct
        );
        var existing = existingRels.FirstOrDefault(r =>
            r.TenantId == tenantId
            && r.SourcePartyId == guardianPartyId
            && r.TargetPartyId == childPartyId
            && r.RelationshipType == PartyRelationshipType.Guardian
            && r.ValidTo == null
        );

        if (existing != null)
        {
            return new CanonicalGuardianLinkDto(
                existing.Id,
                guardianPartyId,
                childPartyId,
                "Guardian"
            );
        }

        var relationship = new PartyRelationship
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SourcePartyId = guardianPartyId,
            TargetPartyId = childPartyId,
            RelationshipType = PartyRelationshipType.Guardian,
            ValidFrom = DateTime.UtcNow,
            ValidTo = null,
        };

        await _relationships.AddAsync(relationship, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Concurrent race check: verify if another thread committed the relationship
            var (retryRels, _) = await _relationships.GetPagedAsync(
                tenantId,
                1,
                100,
                null,
                guardianPartyId,
                CancellationToken.None
            );
            var created = retryRels.FirstOrDefault(r =>
                r.TenantId == tenantId
                && r.SourcePartyId == guardianPartyId
                && r.TargetPartyId == childPartyId
                && r.RelationshipType == PartyRelationshipType.Guardian
                && r.ValidTo == null
            );

            if (created != null)
            {
                return new CanonicalGuardianLinkDto(
                    created.Id,
                    guardianPartyId,
                    childPartyId,
                    "Guardian"
                );
            }

            return Error.Conflict(
                "GuardianRelationshipConflict",
                $"Failed to persist guardian relationship: {ex.Message}"
            );
        }

        return new CanonicalGuardianLinkDto(
            relationship.Id,
            guardianPartyId,
            childPartyId,
            "Guardian"
        );
    }

    public async Task<Result<CanonicalPartyPersonDto?>> GetPersonByPartyIdAsync(
        Guid tenantId,
        Guid partyId,
        CancellationToken ct = default
    )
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
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            IReadOnlyList<CanonicalPartyPersonDto> empty =
                Array.Empty<CanonicalPartyPersonDto>();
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
