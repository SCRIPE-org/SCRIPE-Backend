namespace Hrms.Domain.Enums;

/// <summary>
/// Operational status of a compensation component.
/// </summary>
public enum CompensationComponentStatus
{
    /// <summary>Active and effective for calculation and reporting.</summary>
    Active = 1,

    /// <summary>Past its effective window or deactivated.</summary>
    Inactive = 2,

    /// <summary>Explicitly cancelled with recorded administrative reason.</summary>
    Cancelled = 3
}

