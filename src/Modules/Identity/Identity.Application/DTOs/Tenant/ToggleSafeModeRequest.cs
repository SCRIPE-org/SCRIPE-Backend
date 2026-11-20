namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to toggle safe mode for a tenant.
/// </summary>
public record ToggleSafeModeRequest
{
    /// <summary>
    /// True to enable safe mode, false to disable.
    /// </summary>
    public bool Enable { get; init; }
}
