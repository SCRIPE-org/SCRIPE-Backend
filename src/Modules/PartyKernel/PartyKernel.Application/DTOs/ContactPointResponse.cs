namespace PartyKernel.Application.DTOs;

/// <summary>
      /// ContactPoint detail response DTO
      /// </summary>
public sealed record ContactPointResponse(
string Id,
Guid PartyId,
string Type,
string Value,
bool IsPrimary,
DateTime CreatedAt,
DateTime? ModifiedAt
);