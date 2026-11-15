using Core.Application.Abstractions;

namespace Venue.Application;

/// <summary>
/// Sovereign Venue module entity type catalog consolidating all facility operations
/// and resource scheduling/booking entities under the authoritative "Venue" module key.
/// </summary>
public sealed class VenueEntityTypeCatalog : IEntityTypeCatalog
{
    /// <inheritdoc />
    public void Register(IEntityTypeRegistry registry)
    {
        // Consolidated authoritative registration under module key "Venue"
        // The frontend currently binds these screens to the legacy keys below.
        // Keep the canonical aliases available without claiming that the
        // frontend renders custom fields for them.
        registry.Register(
            "venue.venue-profile",
            "Venue",
            "Venue Profile",
            "الملف التشغيلي للمنشأة",
            "venue-profiles",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.facility",
            "Venue",
            "Facility",
            "المرفق",
            "facilities",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.facility-resource-profile",
            "Venue",
            "Facility Resource Profile",
            "ملف مورد المرفق",
            "facility-resource-profiles",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.schedulable-resource",
            "Venue",
            "Schedulable Resource",
            "المورد القابل للجدولة",
            "schedulable-resources",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.reservation",
            "Venue",
            "Reservation",
            "الحجز",
            "reservations",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.blackout",
            "Venue",
            "Blackout",
            "فترة الإغلاق",
            "blackouts",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.maintenance-block",
            "Venue",
            "Maintenance Block",
            "فترة الصيانة",
            "maintenance-blocks",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.availability-calendar",
            "Venue",
            "Availability Calendar",
            "تقويم التوفر",
            "availability-calendars",
            hasFrontendScreen: false
        );
        registry.Register(
            "venue.availability-exception",
            "Venue",
            "Availability Exception",
            "استثناء التوفر",
            "availability-exceptions",
            hasFrontendScreen: false
        );

        // Backward compatibility mappings
        registry.Register(
            "facilityoperations.venue-profile",
            "Venue",
            "Venue Profile (Legacy)",
            "الملف التشغيلي للمنشأة",
            "venue-profiles"
        );
        registry.Register(
            "facilityoperations.facility",
            "Venue",
            "Facility (Legacy)",
            "المرفق",
            "facilities"
        );
        registry.Register(
            "facilityoperations.facility-resource-profile",
            "Venue",
            "Facility Resource Profile (Legacy)",
            "ملف مورد المرفق",
            "facility-resource-profiles",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.schedulable-resource",
            "Venue",
            "Schedulable Resource (Legacy)",
            "المورد القابل للجدولة",
            "schedulable-resources",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.reservation",
            "Venue",
            "Reservation (Legacy)",
            "الحجز",
            "reservations",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.blackout",
            "Venue",
            "Blackout (Legacy)",
            "فترة الإغلاق",
            "blackouts",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.maintenance-block",
            "Venue",
            "Maintenance Block (Legacy)",
            "فترة الصيانة",
            "maintenance-blocks",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.availability-calendar",
            "Venue",
            "Availability Calendar (Legacy)",
            "تقويم التوفر",
            "availability-calendars",
            hasFrontendScreen: false
        );
        registry.Register(
            "resourceschedulingbooking.availability-exception",
            "Venue",
            "Availability Exception (Legacy)",
            "استثناء التوفر",
            "availability-exceptions",
            hasFrontendScreen: false
        );
    }
}
