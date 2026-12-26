namespace Contacts.Application.DTOs;

/// <summary>
/// ContactRole list response DTO (used in paginated lists)
/// </summary>
public sealed record ContactRoleListResponse(
    string Id,
    string ContactId,
    string RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt
);
