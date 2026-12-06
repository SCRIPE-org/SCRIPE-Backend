using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Configuration options for multi-tenant database Row-Level Security (RLS) enforcement,
/// bound to the <c>Database:RowLevelSecurity</c> configuration section.
/// </summary>
public sealed class RowLevelSecurityOptions
{
    /// <summary>
    /// Configuration section path for Row-Level Security settings.
    /// </summary>
    public const string SectionName = "Database:RowLevelSecurity";

    /// <summary>
    /// Gets or sets whether Row-Level Security interceptors and guards are enabled.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the runtime enforcement mode across all environments.
    /// Defaults to <see cref="RlsEnforcementMode.Enforce"/>.
    /// </summary>
    public RlsEnforcementMode EnforcementMode { get; set; } = RlsEnforcementMode.Enforce;

    /// <summary>
    /// Gets or sets whether startup verification probes the connected relational database
    /// to confirm the runtime role does not possess RLS-bypassing privileges.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool VerifyRuntimeRoleOnStartup { get; set; } = true;

    /// <summary>
    /// Gets or sets whether an unrestricted database runtime role is permitted in the
    /// <c>Development</c> environment without failing startup. Ignored outside Development.
    /// Defaults to <c>false</c>.
    /// </summary>
    public bool AllowUnrestrictedRuntimeRoleInDevelopment { get; set; } = false;

    /// <summary>
    /// Gets a value indicating whether RLS context stamping and enforcement are active.
    /// </summary>
    public bool IsActive => Enabled && EnforcementMode != RlsEnforcementMode.Off;
}
