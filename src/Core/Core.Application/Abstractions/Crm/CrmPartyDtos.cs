namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Masked summary projection of a Party entity for CRM search and cross-module reference.
/// </summary>
public sealed record CrmPartyMaskedSummaryDto(
    Guid PartyId,
    string LegalNameEn,
    string? LegalNameAr,
    string PartyKind,
    bool IsActive,
    string? PrimaryEmail = null,
    string? PrimaryPhone = null
);

/// <summary>
/// Contact point projection (email, phone, URL) associated with a Party.
/// </summary>
public sealed record CrmPartyContactPointDto(
    Guid ContactPointId,
    Guid PartyId,
    string Kind,
    string Value,
    bool IsPrimary,
    bool IsVerified
);

/// <summary>
/// Effective-dated relationship projection between parties (e.g., employment, subsidiary).
/// </summary>
public sealed record CrmPartyDatedRelationshipDto(
    Guid RelationshipId,
    Guid SourcePartyId,
    Guid TargetPartyId,
    string RelationshipKind,
    DateTime EffectiveFromUtc,
    DateTime? EffectiveThruUtc
);
