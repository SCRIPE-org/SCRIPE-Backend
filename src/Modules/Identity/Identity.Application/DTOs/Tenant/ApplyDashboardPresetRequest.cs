namespace Identity.Application.DTOs.Tenant;

/// <summary>Request to apply a preset to the current tenant's dashboard settings.</summary>
public sealed record ApplyDashboardPresetRequest
{
    /// <summary>Gets the encrypted identifier of the dashboard preset to apply.</summary>
    public string PresetId { get; init; } = null!;
}
