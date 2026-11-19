namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents the runtime registration status and version metadata of a loaded module.
/// </summary>
public sealed record ModuleHealthDto
{
    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the HTTP API route prefix exposed by the module.</summary>
    public string RoutePrefix { get; init; } = string.Empty;

    /// <summary>Gets the semantic version string.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Active";

    /// <summary>Gets a value indicating whether the module or item is active.</summary>
    public bool IsActive { get; init; } = true;
}
