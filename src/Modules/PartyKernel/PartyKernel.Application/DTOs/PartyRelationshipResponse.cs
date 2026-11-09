namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyRelationship detail response DTO
/// </summary>
public sealed record PartyRelationshipResponse(
    string Id,
    string SourcePartyId,
    string TargetPartyId,
    string RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
