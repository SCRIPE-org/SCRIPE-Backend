namespace Venue.Application.Queries;

/// <summary>
/// Stable codes for <see cref="PublicationBlocker"/> — distinct from the general API
/// <c>ErrorCodes</c> catalog: these describe checklist findings in a report, not an HTTP
/// <c>Result</c> failure.
/// </summary>
public static class PublicationBlockerCodes
{
    /// <summary>Blocker code emitted when the schedulable resource has been archived.</summary>
    public const string ResourceArchived = "RESOURCE_ARCHIVED";

    /// <summary>Blocker code emitted when the linked facility resource profile is missing or inactive.</summary>
    public const string ProfileNotOperational = "PROFILE_NOT_OPERATIONAL";

    /// <summary>Blocker code emitted when the facility resource profile has no operating policy configured.</summary>
    public const string ProfileMissingOperatingPolicy = "PROFILE_MISSING_OPERATING_POLICY";

    /// <summary>Blocker code emitted when the facility resource profile has no configured usage types.</summary>
    public const string ProfileMissingUsageTypes = "PROFILE_MISSING_USAGE_TYPES";

    /// <summary>Blocker code emitted when a composite schedulable resource has no non-archived child resources.</summary>
    public const string CompositeMissingChildren = "COMPOSITE_MISSING_CHILDREN";

    /// <summary>Blocker code emitted when a leaf resource has a missing or invalid capacity policy.</summary>
    public const string CapacityPolicyInvalid = "CAPACITY_POLICY_INVALID";

    /// <summary>Blocker code emitted when a leaf resource has no active availability calendar covering current or future dates.</summary>
    public const string AvailabilityCalendarMissing = "AVAILABILITY_CALENDAR_MISSING";
}
