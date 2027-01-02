using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Pure Haversine distance calculator and server-side construction-site geofence validator.
/// </summary>
public static class GpsDistanceCalculator
{
    private const double EarthRadiusMeters = 6_371_000.0;

    /// <summary>
    /// Computes great-circle distance in meters between two WGS84 GPS coordinates.
    /// </summary>
    public static decimal CalculateDistanceMeters(
        decimal lat1,
        decimal lon1,
        decimal lat2,
        decimal lon2
    )
    {
        double phi1 = ToRadians((double)lat1);
        double phi2 = ToRadians((double)lat2);
        double dPhi = ToRadians((double)(lat2 - lat1));
        double dLambda = ToRadians((double)(lon2 - lon1));

        double a =
            Math.Sin(dPhi / 2.0) * Math.Sin(dPhi / 2.0)
            + Math.Cos(phi1)
                * Math.Cos(phi2)
                * Math.Sin(dLambda / 2.0)
                * Math.Sin(dLambda / 2.0);
        double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
        return Math.Round((decimal)(EarthRadiusMeters * c), 2, MidpointRounding.AwayFromZero);
    }

    public static bool AreValidCoordinates(decimal? latitude, decimal? longitude) =>
        latitude.HasValue
        && longitude.HasValue
        && latitude.Value >= -90m
        && latitude.Value <= 90m
        && longitude.Value >= -180m
        && longitude.Value <= 180m;

    /// <summary>
    /// Evaluates a GPS punch against an optional construction site's coordinates and geofence radius.
    /// </summary>
    public static (GeofenceValidationStatus Status, decimal? DistanceMeters) EvaluateSiteGeofence(
        ConstructionSite? site,
        decimal? punchLat,
        decimal? punchLon
    )
    {
        if (!AreValidCoordinates(punchLat, punchLon))
        {
            return (GeofenceValidationStatus.LocationUnavailable, null);
        }

        if (site is null)
        {
            return (GeofenceValidationStatus.NotApplicable, null);
        }

        if (!AreValidCoordinates(site.Latitude, site.Longitude))
        {
            return (GeofenceValidationStatus.SiteUnconfigured, null);
        }

        var distance = CalculateDistanceMeters(
            punchLat!.Value,
            punchLon!.Value,
            site.Latitude!.Value,
            site.Longitude!.Value
        );

        if (!site.RequireGeofenceCheck)
        {
            return (GeofenceValidationStatus.NotApplicable, distance);
        }

        return distance <= site.GeofenceRadiusMeters
            ? (GeofenceValidationStatus.InsideGeofence, distance)
            : (GeofenceValidationStatus.OutsideGeofence, distance);
    }

    private static double ToRadians(double degrees) => degrees * (Math.PI / 180.0);
}
