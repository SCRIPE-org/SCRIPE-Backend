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
