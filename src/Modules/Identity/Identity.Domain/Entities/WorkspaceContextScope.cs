namespace Identity.Domain.Entities;

/// <summary>
/// Controls workspace visibility based on the current navigation context.
/// Mirrors Core.Application.Abstractions.Seeding.WorkspaceContextScope
/// (separate enum to avoid cross-layer dependency).
/// </summary>
public enum WorkspaceContextScope
{
    /// <summary>Visible in both platform and tenant contexts.</summary>
    Both = 0,

    /// <summary>Visible only at platform level (no tenant drilled into).</summary>
    PlatformOnly = 1,

    /// <summary>Visible only when drilled into a tenant or as a native tenant admin.</summary>
    TenantOnly = 2,
}
