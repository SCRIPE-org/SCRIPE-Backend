namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to publish draft branding with optimistic concurrency.
/// </summary>
public record PublishBrandingRequest
{
    /// <summary>
    /// Expected version number. Server returns 409 if stale.
    /// </summary>
    public int ExpectedVersion { get; init; }
}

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
