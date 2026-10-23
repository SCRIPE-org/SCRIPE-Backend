namespace PartyKernel.Application.DTOs;

/// <summary>
/// PartyRelationship list response DTO (used in paginated lists)
/// </summary>
public sealed record PartyRelationshipListResponse(
    string Id,
    string SourcePartyId,
    string TargetPartyId,
    string RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt
);
