namespace Contacts.Application.DTOs;

/// <summary>
/// ContactRelationship detail response DTO
/// </summary>
public sealed record ContactRelationshipResponse(
    string Id,
    string SourceContactId,
    string TargetContactId,
    string RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
