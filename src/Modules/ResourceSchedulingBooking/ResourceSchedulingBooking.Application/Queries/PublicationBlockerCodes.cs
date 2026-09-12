namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// Stable codes for <see cref="PublicationBlocker"/> — distinct from the general API
/// <c>ErrorCodes</c> catalog: these describe checklist findings in a report, not an HTTP
/// <c>Result</c> failure.
/// </summary>
public static class PublicationBlockerCodes
{
    public const string ResourceArchived = "RESOURCE_ARCHIVED";
    public const string ProfileNotOperational = "PROFILE_NOT_OPERATIONAL";
    public const string ProfileMissingOperatingPolicy = "PROFILE_MISSING_OPERATING_POLICY";
    public const string ProfileMissingUsageTypes = "PROFILE_MISSING_USAGE_TYPES";
    public const string CompositeMissingChildren = "COMPOSITE_MISSING_CHILDREN";
    public const string CapacityPolicyInvalid = "CAPACITY_POLICY_INVALID";
    public const string AvailabilityCalendarMissing = "AVAILABILITY_CALENDAR_MISSING";
}
