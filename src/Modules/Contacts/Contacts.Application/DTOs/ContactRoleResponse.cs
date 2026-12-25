namespace Contacts.Application.DTOs;

/// <summary>
/// ContactRole detail response DTO
/// </summary>
public sealed record PartyRoleResponse(
    string Id,
    string ContactId,
    string RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
