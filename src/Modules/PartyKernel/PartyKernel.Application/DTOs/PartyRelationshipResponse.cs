namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyRelationship detail response DTO
      /// </summary>
public sealed record PartyRelationshipResponse(
string Id,
Guid SourcePartyId,
Guid TargetPartyId,
string RelationshipType,
DateTime ValidFrom,
DateTime? ValidTo,
DateTime CreatedAt,
DateTime? ModifiedAt
);