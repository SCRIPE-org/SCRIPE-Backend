namespace PartyKernel.Application.DTOs;

/// <summary>
/// Safe canonical profile projection. Sensitive person and organization attributes
/// (date of birth, minor status, tax identifiers) remain behind their dedicated FLS routes.
/// </summary>
public sealed record PartyProfileResponse(
    string Id,
    string Type,
    string? DisplayName,
    string? FullName,
    string? LegalName,
    byte[]? RowVersion = null,
    string? GivenName = null,
    string? MiddleNames = null,
    string? FamilyName = null,
    DateTime CreatedAt = default,
    DateTime? ModifiedAt = null
);
