namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyPerson list response DTO (used in paginated lists)
/// </summary>
public sealed record PartyPersonListResponse(
string Id,
string? FirstName,
string? LastName,
DateTime? DateOfBirth,
bool IsMinor,
string? FullName = null
);
