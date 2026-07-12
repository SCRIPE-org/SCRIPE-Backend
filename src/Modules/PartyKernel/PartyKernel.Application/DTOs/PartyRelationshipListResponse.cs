namespace PartyKernel.Application.DTOs;

/// <summary>
      /// PartyRelationship list response DTO (used in paginated lists)
      /// </summary>
public sealed record PartyRelationshipListResponse(
string Id,
string RelationshipType,
DateTime ValidFrom,
DateTime? ValidTo
);