namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyPerson detail response DTO
/// </summary>
public sealed record PartyPersonResponse(
    string Id,
    string? PartyId,
    string? FirstName,
    string? LastName,
    DateTime? DateOfBirth,
    bool IsMinor,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? FullName = null,
    string? GivenName = null,
    string? MiddleNames = null,
    string? FamilyName = null,
    string? EncryptedPartyId = null
);
