namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a registered cross-module entity type entry.
/// </summary>
public record EntityTypeResponse(
    string Key,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr
);
