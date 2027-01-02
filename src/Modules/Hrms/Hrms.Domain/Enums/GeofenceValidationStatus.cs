namespace Hrms.Domain.Enums;

/// <summary>Server-side geofence validation outcome for GPS attendance punches.</summary>
public enum GeofenceValidationStatus
{
    NotApplicable = 0,
    InsideGeofence = 1,
    OutsideGeofence = 2,
    LocationUnavailable = 3,
    SiteUnconfigured = 4,
}
