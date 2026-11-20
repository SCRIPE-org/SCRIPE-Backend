using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// DTO for a single group restriction entry.
/// </summary>
public sealed record GroupRestrictionDto(
    [Required] [MaxLength(100)] string PermissionCode,
    [Required] IReadOnlyList<string> RestrictedFields
);
