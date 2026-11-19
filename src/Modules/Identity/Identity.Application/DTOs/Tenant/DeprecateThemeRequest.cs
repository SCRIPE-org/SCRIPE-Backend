namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to deprecate a theme (system admin only).
/// </summary>
public record DeprecateThemeRequest
{
    /// <summary>Gets an optional deprecation notice message shown to administrators.</summary>
    public string? DeprecationNotice { get; init; }

    /// <summary>Gets the slug of the recommended replacement theme when deprecated.</summary>
    public string? ReplacedBySlug { get; init; }
}
