namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyRole list response DTO (used in paginated lists)
/// </summary>
public sealed record PartyRoleListResponse(
    string Id,
    string PartyId,
    string RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt
);
