namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyPerson detail response DTO
      /// </summary>
public sealed record PartyPersonResponse(
string Id,
Guid PartyId,
string FirstName,
string LastName,
DateTime? DateOfBirth,
bool IsMinor,
DateTime CreatedAt,
DateTime? ModifiedAt
);