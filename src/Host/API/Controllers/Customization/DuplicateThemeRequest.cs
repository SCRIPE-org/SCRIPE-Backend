namespace API.Controllers;

/// <summary>
/// Request payload for duplicating an existing theme under a new slug and name.
/// </summary>
public sealed record DuplicateThemeRequest
{
    /// <summary>
    /// Gets the unique slug for the duplicated theme variant.
    /// </summary>
    public string NewSlug { get; init; } = null!;

    /// <summary>
    /// Gets the display name for the duplicated theme variant.
    /// </summary>
    public string NewName { get; init; } = null!;
}
