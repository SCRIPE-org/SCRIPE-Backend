namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a registered cross-module entity type entry.
/// </summary>
/// <param name="HasFrontendScreen">
/// False when no frontend screen renders this entity type's custom fields yet.
/// The definitions admin groups these separately and warns before an admin
/// defines a field that would render nowhere â€” the values API works for them
/// regardless. Sourced from the entity-type registry, not inferred here.
/// </param>
/// <param name="PermissionResource">
/// The permission resource that guards this entity type's own data (e.g.
/// `party-people`) â€” the same resource its values read/write authorizes against, and
/// the key that field-level restrictions are recorded under.
///
/// Exposed for the restricted-field picker (Tier 1 slice 7): restrictions are
/// configured per permission resource, while custom fields are defined per entity
/// type, and until now nothing let a client translate between the two. The mapping is
/// **one-to-many** â€” several entity types can share one resource (`media.medias` and
/// `media.file` both register `medias`) â€” so a consumer resolving a resource must
/// union across every entity type that reports it, not stop at the first match.
///
/// Deliberately sourced from the registry rather than derived client-side: a screen's
/// own `resource` string is NOT a reliable substitute (two Compliance screens declare
/// a resource that does not exist â€” see
/// `reports/SCRIPE_Compliance_Screen_Resource_Drift_Finding.md`), and screen configs
/// cover only 30 of the 55 registered entity types.
/// </param>
/// <summary>
/// Represents the EntityTypeResponse type.
/// </summary>
public record EntityTypeResponse(
    string Key,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr,
    bool HasFrontendScreen,
    string PermissionResource
);
