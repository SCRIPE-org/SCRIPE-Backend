namespace Core.Domain.Enums;

/// <summary>
/// Explicit organizational scope classification governing visibility and authorization
/// for commercial, pricing, and financial records.
/// </summary>
public enum OperationalScopeLevel
{
    /// <summary>Corporate / tenant-wide record requiring explicit tenant-wide scope to access or mutate.</summary>
    Tenant = 0,

    /// <summary>Scoped to an OrganizationCore Branch.</summary>
    Branch = 1,

    /// <summary>Scoped to an OrganizationCore Site.</summary>
    Site = 2,

    /// <summary>Scoped to an OrganizationCore Department.</summary>
    Department = 3,

    /// <summary>Scoped to a Venue FacilityResourceProfile.</summary>
    FacilityResource = 4,

    /// <summary>Header spans multiple operational scopes; line-level scope governs access and settlement.</summary>
    Consolidated = 5,
}
