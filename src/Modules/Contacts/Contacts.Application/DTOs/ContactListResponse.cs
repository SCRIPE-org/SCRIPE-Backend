namespace Contacts.Application.DTOs;

/// <summary>
/// Contact list response DTO (used in paginated lists)
/// </summary>
public sealed record ContactListResponse(
    string Id,
    string Type,
    string DisplayName,
    string? LinkedUserId,
    string? LinkedCustomerAccountId,
    DateTime CreatedAt = default,
    DateTime? ModifiedAt = null,
    string? FullName = null,
    string? LegalName = null,
    string? PrimaryPhone = null,
    string? PrimaryEmail = null,
    IReadOnlyList<string>? Roles = null
);
