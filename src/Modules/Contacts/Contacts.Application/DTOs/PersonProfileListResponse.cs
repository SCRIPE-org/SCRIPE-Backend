namespace Contacts.Application.DTOs;

/// <summary>
/// PersonProfile list response DTO (used in paginated lists)
/// </summary>
public sealed record PersonProfileListResponse(
    string Id,
    string ContactId,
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
