namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyPerson list response DTO (used in paginated lists)
/// </summary>
public sealed record PartyPersonListResponse(
    string Id,
    string PartyId,
    string? FirstName,
    string? LastName,
    DateTime? DateOfBirth,
    bool IsMinor,
    DateTime CreatedAt,
    string? FullName = null,
    string? GivenName = null,
    string? MiddleNames = null,
    string? FamilyName = null,
    DateTime? ModifiedAt = null
);

