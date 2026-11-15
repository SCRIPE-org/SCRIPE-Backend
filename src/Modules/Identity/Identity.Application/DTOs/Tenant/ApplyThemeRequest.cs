namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to apply a theme to the current tenant's draft.
/// MergeWithCurrent controls whether the theme replaces the draft entirely
/// or is deep-merged (preserving blocks, a11y, custom CSS).
/// All merge logic is computed server-side.
/// </summary>
public record ApplyThemeRequest
{
    /// <summary>
    /// If true, deep-merge theme tokens over current draft (preserves blocks, a11y, CSS).
    /// If false (default), replaces the entire draft with the theme snapshot.
    /// </summary>
    public bool MergeWithCurrent { get; init; } = false;
}
