namespace PartyKernel.Application.DTOs;

/// <summary>
/// Safe selector result. Id is the encrypted canonical Party ID; no subtype IDs, contacts,
/// linked account IDs, DOB, minor status, or tax identifiers are returned.
/// </summary>
public sealed record PartyContactLookupResponse(
    string Id,
    string Type,
    string DisplayName,
    string? FullName,
    string? LegalName
);
