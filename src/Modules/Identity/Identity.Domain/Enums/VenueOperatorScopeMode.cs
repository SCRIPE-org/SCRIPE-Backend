namespace Identity.Domain.Enums;

/// <summary>
/// Durable tenant policy governing Site/Facility/Resource authorization for Venue operations.
/// </summary>
public enum VenueOperatorScopeMode
{
    /// <summary>Legacy-compatible behavior: tenant-authorized operators can use all tenant resources.</summary>
    TenantWide = 0,

    /// <summary>Default deny unless protected-owner, explicit override or a matching scope grant permits access.</summary>
    Restricted = 1,
}
