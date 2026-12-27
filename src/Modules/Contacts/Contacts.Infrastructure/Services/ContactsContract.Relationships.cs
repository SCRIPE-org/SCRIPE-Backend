using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Infrastructure.Services;

public sealed partial class ContactsContract
{
    public async Task<Result<CanonicalGuardianLinkDto>> EnsureGuardianRelationshipAsync(
        Guid tenantId,
        Guid guardianContactId,
        Guid childContactId,
        CancellationToken ct = default
    )
    {
        if (
            tenantId == Guid.Empty
            || guardianContactId == Guid.Empty
            || childContactId == Guid.Empty
        )
        {
            return Error.Validation(
                ErrorCodes.Required,
                "TenantId, GuardianContactId, and ChildContactId are required."
            );
        }

        if (guardianContactId == childContactId)
        {
            return Error.Validation(
                "InvalidRelationship",
                "Guardian ContactId and Child ContactId cannot be identical."
            );
        }

        // Verify guardian contact exists in tenant
        var guardianContact = await _contacts.GetByIdAsync(guardianContactId, ct);
        if (guardianContact == null || guardianContact.TenantId != tenantId)
        {
            return Error.NotFound(
                "GuardianNotFound",
                $"Guardian contact {guardianContactId} does not exist in this tenant."
            );
        }

        // Verify child contact exists in tenant
        var childContact = await _contacts.GetByIdAsync(childContactId, ct);
        if (childContact == null || childContact.TenantId != tenantId)
        {
            return Error.NotFound(
                "ChildNotFound",
                $"Child contact {childContactId} does not exist in this tenant."
            );
        }

        // Check if relationship already exists
        var (existingRels, _) = await _relationships.GetPagedAsync(
            tenantId,
            1,
            100,
            null,
            guardianContactId,
            ct
        );
        var existing = existingRels.FirstOrDefault(r =>
            r.TenantId == tenantId
            && r.SourceContactId == guardianContactId
            && r.TargetContactId == childContactId
            && r.RelationshipType == ContactRelationshipType.Guardian
            && r.ValidTo == null
        );

        if (existing != null)
        {
            return new CanonicalGuardianLinkDto(
                existing.Id,
                guardianContactId,
                childContactId,
                "Guardian"
            );
        }

        var relationship = new ContactRelationship
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SourceContactId = guardianContactId,
            TargetContactId = childContactId,
            RelationshipType = ContactRelationshipType.Guardian,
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
                guardianContactId,
                CancellationToken.None
            );
            var created = retryRels.FirstOrDefault(r =>
                r.TenantId == tenantId
                && r.SourceContactId == guardianContactId
                && r.TargetContactId == childContactId
                && r.RelationshipType == ContactRelationshipType.Guardian
                && r.ValidTo == null
            );

            if (created != null)
            {
                return new CanonicalGuardianLinkDto(
                    created.Id,
                    guardianContactId,
                    childContactId,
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
            guardianContactId,
            childContactId,
            "Guardian"
        );
    }

    public async Task<Result<CanonicalPersonContactDto?>> GetPersonByContactIdAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || contactId == Guid.Empty)
        {
            return Result.Success<CanonicalPersonContactDto?>(null);
        }

        var contact = await _contacts.GetByIdAsync(contactId, ct);
        if (contact == null || contact.TenantId != tenantId)
        {
            return Result.Success<CanonicalPersonContactDto?>(null);
        }

        var person = await _people.GetByContactIdAsync(contactId, ct);
        if (person == null)
        {
            return Result.Success<CanonicalPersonContactDto?>(null);
        }

        var dto = new CanonicalPersonContactDto(
            contact.Id,
            contact.TenantId.GetValueOrDefault(),
            person.FullName,
            person.GivenName,
            person.FamilyName,
            person.DateOfBirth.HasValue ? DateOnly.FromDateTime(person.DateOfBirth.Value) : null,
            person.IsMinor,
            null,
            contact.DisplayName
        );

        return Result.Success<CanonicalPersonContactDto?>(dto);
    }

    public async Task<Result<IReadOnlyList<CanonicalPersonContactDto>>> SearchPeopleAsync(
        Guid tenantId,
        string search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            IReadOnlyList<CanonicalPersonContactDto> empty =
                Array.Empty<CanonicalPersonContactDto>();
            return Result.Success(empty);
        }

        var (items, _) = await _people.GetPagedAsync(page, pageSize, search, ct);
        var dtos = items
            .Where(p => p.TenantId == tenantId)
            .Select(p => new CanonicalPersonContactDto(
                p.ContactId,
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

        IReadOnlyList<CanonicalPersonContactDto> result = dtos;
        return Result.Success(result);
    }
}
