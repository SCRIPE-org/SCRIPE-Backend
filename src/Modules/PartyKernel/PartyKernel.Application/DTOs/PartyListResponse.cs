namespace PartyKernel.Application.DTOs;

/// <summary>
      /// Party list response DTO (used in paginated lists)
      /// </summary>
public sealed record PartyListResponse(
string Id,
string Type,
string DisplayName,
Guid? LinkedAdminId,
Guid? LinkedUserId
);