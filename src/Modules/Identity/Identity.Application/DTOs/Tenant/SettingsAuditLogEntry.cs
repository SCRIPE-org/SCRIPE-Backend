namespace Identity.Application.DTOs.Tenant;

/// <summary>A single entry in the settings version history.</summary>
public record SettingsAuditLogEntry
{
    /// <summary>Gets the settings snapshot version number recorded for this audit entry.</summary>
    public int VersionNumber { get; init; }

    /// <summary>Gets the type of settings modification (e.g., Update, Publish, Reset).</summary>
    public string ChangeType { get; init; } = string.Empty;

    /// <summary>Gets the display name of the administrator who performed the change.</summary>
    public string? ChangedByAdminName { get; init; }

    /// <summary>Gets the UTC timestamp when the settings change occurred.</summary>
    public DateTime ChangedAt { get; init; }
}
