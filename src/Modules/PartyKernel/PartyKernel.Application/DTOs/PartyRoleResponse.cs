namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyRole detail response DTO
      /// </summary>
public sealed record PartyRoleResponse(
string Id,
Guid PartyId,
string RoleType,
DateTime ValidFrom,
DateTime? ValidTo,
DateTime CreatedAt,
DateTime? ModifiedAt
);