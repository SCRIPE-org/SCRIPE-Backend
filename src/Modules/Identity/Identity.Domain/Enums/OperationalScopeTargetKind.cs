namespace Identity.Domain.Enums;

/// <summary>
/// Generic operational hierarchy target represented by an Identity-owned scope grant.
/// Target IDs are deliberately scalar references; no cross-module foreign key is created.
/// </summary>
public enum OperationalScopeTargetKind
{
    /// <summary>
    /// Physical site target within the operational hierarchy.
    /// </summary>
    Site = 0,

    /// <summary>
    /// Facility target within a site.
    /// </summary>
    Facility = 1,

    /// <summary>
    /// Individual schedulable or operational resource target.
    /// </summary>
    Resource = 2,

    /// <summary>
    /// Whole tenant context target.
    /// </summary>
    TenantContext = 3,

    /// <summary>
    /// Organization branch target within the tenant hierarchy.
    /// </summary>
    Branch = 4,

    /// <summary>
    /// Organizational department target within the tenant hierarchy (Option D Axis 3).
    /// </summary>
    Department = 5,
}
