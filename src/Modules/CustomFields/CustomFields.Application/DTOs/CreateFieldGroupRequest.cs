using System.ComponentModel.DataAnnotations;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for creating a field group.
/// </summary>
public sealed record CreateFieldGroupRequest(
    [Required] [MaxLength(100)] string EntityTypeKey,
    /// <summary>
    /// Immutable machine key, unique per (tenant, entity type) — the group's portable identity
    /// (Wave 6 row 6.5). Same grammar as <c>CreateCustomFieldRequest.Key</c>, so an import can
    /// sanitize both with one rule.
    ///
    /// Absent from <c>UpdateFieldGroupRequest</c> on purpose: a re-import matches on this value, so a
    /// rename would silently turn an update into a create against a previously exported bundle.
    /// </summary>
    [Required]
    [MaxLength(100)]
    [RegularExpression(
        "^[a-z][a-z0-9_]*$",
        ErrorMessage = "StableKey must start with a lowercase letter and contain only lowercase letters, numbers, and underscores (e.g. 'personal_info')."
    )]
        string StableKey,
    [Required] [MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    int SortOrder,
    bool IsGlobal = false
);
