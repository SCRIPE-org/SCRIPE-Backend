namespace Contacts.Application.DTOs;

/// <summary>
/// ContactRelationship list response DTO (used in paginated lists)
/// </summary>
public sealed record ContactRelationshipListResponse(
    string Id,
    string SourceContactId,
    string TargetContactId,
    string RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt
);
