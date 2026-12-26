namespace Contacts.Application.DTOs;

/// <summary>
/// PersonProfile detail response DTO
/// </summary>
public sealed record PersonProfileResponse(
    string Id,
    string? ContactId,
    string? FirstName,
    string? LastName,
    DateTime? DateOfBirth,
    bool IsMinor,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? FullName = null,
    string? GivenName = null,
    string? MiddleNames = null,
    string? FamilyName = null
);
