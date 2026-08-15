namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a registered cross-module entity type entry.
/// </summary>
/// <param name="HasFrontendScreen">
/// False when no frontend screen renders this entity type's custom fields yet.
/// The definitions admin groups these separately and warns before an admin
/// defines a field that would render nowhere — the values API works for them
/// regardless. Sourced from the entity-type registry, not inferred here.
/// </param>
public record EntityTypeResponse(
    string Key,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr,
    bool HasFrontendScreen
);
