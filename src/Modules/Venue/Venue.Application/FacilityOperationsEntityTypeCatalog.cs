using Core.Application.Abstractions;

namespace Venue.Application;

/// <summary>
/// Represents the FacilityOperationsEntityTypeCatalog type.
/// </summary>
[Obsolete("Use VenueEntityTypeCatalog directly.")]
public sealed class FacilityOperationsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("facilityoperations.venue-profile", "FacilityOperations", "Venue Profile", "الملف التشغيلي للمنشأة", "venue-profiles");
        registry.Register("facilityoperations.facility", "FacilityOperations", "Facility", "المرفق", "facilities");
        // hasFrontendScreen: false — this module's frontend covers Facility and
        // Venue Profile only; no resource-profile screen exists yet. Works over
        // the values API today.
        registry.Register("facilityoperations.facility-resource-profile", "FacilityOperations", "Facility Resource Profile", "ملف مورد المرفق", "facility-resource-profiles", hasFrontendScreen: false);
    }
}
