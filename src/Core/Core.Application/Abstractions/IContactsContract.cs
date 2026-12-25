using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Canonical person profile summary returned across module boundaries.
/// </summary>
public sealed record CanonicalPersonContactDto(
    Guid ContactId,
    Guid TenantId,
    string FullName,
    string? GivenName,
    string? FamilyName,
    DateOnly? DateOfBirth,
    bool IsMinor,
    string? PrimaryPhone,
    string? DisplayName
);

/// <summary>
/// Canonical guardian relationship summary recorded in PartyKernel.
/// </summary>
public sealed record CanonicalGuardianLinkDto(
    Guid RelationshipId,
    Guid GuardianContactId,
    Guid ChildContactId,
    string RelationshipType
);

/// <summary>
/// Cross-module contract for canonical PartyKernel identity, person creation,
/// and family/guardian relationship management.
/// Prevents shadow identity databases and duplicate party records across modules.
/// </summary>
public interface IContactsContract
{
    /// <summary>
    /// Searches for an existing matching person or creates a canonical Party and PartyPerson in PartyKernel.
    /// Reuses existing Party profiles by idempotency key, national identity, or exact contact point.
    /// </summary>
    Task<Result<Guid>> GetOrCreatePersonContactAsync(
        Guid tenantId,
        string fullName,
        string? givenName,
        string? familyName,
        DateOnly? dateOfBirth,
        bool isMinor,
        string? phone = null,
        string? idempotencyKey = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Records or reuses a canonical Guardian relationship in PartyKernel between a guardian party and child party.
    /// </summary>
    Task<Result<CanonicalGuardianLinkDto>> EnsureGuardianRelationshipAsync(
        Guid tenantId,
        Guid guardianContactId,
        Guid childContactId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a canonical person profile by PartyId.
    /// </summary>
    Task<Result<CanonicalPersonContactDto?>> GetPersonByContactIdAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Searches canonical people in PartyKernel by name, phone, or normalized identifier within the tenant.
    /// </summary>
    Task<Result<IReadOnlyList<CanonicalPersonContactDto>>> SearchPeopleAsync(
        Guid tenantId,
        string search,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default
    );
}
