namespace PartyKernel.Application.DTOs;

/// <summary>
      /// Party detail response DTO
      /// </summary>
public sealed record PartyResponse(
string Id,
string Type,
string DisplayName,
Guid? LinkedAdminId,
Guid? LinkedUserId,
DateTime CreatedAt,
DateTime? ModifiedAt
);