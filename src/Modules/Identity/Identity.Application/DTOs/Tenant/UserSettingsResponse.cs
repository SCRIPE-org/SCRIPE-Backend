namespace Identity.Application.DTOs.Tenant;

/// <summary>Per-user personal settings response.</summary>
public record UserSettingsResponse
{
    /// <summary>Gets the serialized personal workspace and theme preferences JSON for the operator.</summary>
    public string? UserSettingsJson { get; init; }

    /// <summary>Gets the optimistic concurrency token for the operator settings record.</summary>
    public byte[]? RowVersion { get; init; }
}
