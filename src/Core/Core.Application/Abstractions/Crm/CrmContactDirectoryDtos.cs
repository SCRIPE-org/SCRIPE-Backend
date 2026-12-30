namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Masked summary projection of a Contact entity for CRM search and cross-module reference.
/// </summary>
public sealed record CrmContactMaskedSummaryDto(
    Guid ContactId,
    string LegalNameEn,
    string? LegalNameAr,
    string ContactKind,
    bool IsActive,
    string? PrimaryEmail = null,
    string? PrimaryPhone = null
);

/// <summary>
/// Contact point projection (email, phone, URL) associated with a Contact.
/// </summary>
public sealed record CrmContactPointDto(
    Guid ContactPointId,
    Guid ContactId,
    string Kind,
    string Value,
    bool IsPrimary,
    bool IsVerified
);

/// <summary>
/// Effective-dated relationship projection between contacts (e.g., employment, subsidiary).
/// </summary>
public sealed record CrmContactDatedRelationshipDto(
    Guid RelationshipId,
    Guid SourceContactId,
    Guid TargetContactId,
    string RelationshipKind,
    DateTime EffectiveFromUtc,
    DateTime? EffectiveThruUtc
);
