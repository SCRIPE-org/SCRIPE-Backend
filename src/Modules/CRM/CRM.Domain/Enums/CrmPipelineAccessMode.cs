namespace CRM.Domain.Enums;

/// <summary>
/// Access boundary mode governing whether a CRM pipeline participates in standard tenant-wide
/// read scopes or enforces an independent mandatory resource ACL gate (Option D Section 2B).
/// </summary>
public enum CrmPipelineAccessMode
{
    /// <summary>
    /// Standard pipeline: ordinary bound grants (including tenant_all) apply directly.
    /// </summary>
    Standard = 0,

    /// <summary>
    /// Mandatory restricted pipeline: even tenant_all grants cannot read or mutate records in this
    /// pipeline without an active <see cref="Entities.CrmPipelineAccess"/> entry or explicit
    /// <c>crm.pipelines.restricted.override</c> authorization.
    /// </summary>
    Restricted = 1,
}
