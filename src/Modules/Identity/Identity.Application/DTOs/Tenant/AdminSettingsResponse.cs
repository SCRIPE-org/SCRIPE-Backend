namespace Identity.Application.DTOs.Tenant;

/// <summary>Per-admin personal settings response.</summary>
public record AdminSettingsResponse
{
    /// <summary>Gets the serialized personal workspace and theme preferences JSON for the administrator.</summary>
    public string? AdminSettingsJson { get; init; }

    /// <summary>Gets the optimistic concurrency token for the administrator settings record.</summary>
    public byte[]? RowVersion { get; init; }
}
