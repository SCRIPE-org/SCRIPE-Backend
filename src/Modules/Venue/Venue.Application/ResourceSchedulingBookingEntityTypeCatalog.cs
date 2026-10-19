using Core.Application.Abstractions;

namespace Venue.Application;

/// <summary>
/// Represents the ResourceSchedulingBookingEntityTypeCatalog type.
/// </summary>
[Obsolete("Use VenueEntityTypeCatalog directly.")]
public sealed class ResourceSchedulingBookingEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        // hasFrontendScreen: false on all six — this module's only frontend
        // surface is ResourceBuilderView, a bespoke tree view that doesn't go
        // through GenericCrudView and has no Custom Fields section wired to it.
        // schedulable-resource is the closest to closable (a real screen exists,
        // it just needs the same hand-rolled wiring Webhooks/DSR got); the rest
        // have no screen at all. All six work over the values API today.
        registry.Register("resourceschedulingbooking.schedulable-resource", "ResourceSchedulingBooking", "Schedulable Resource", "المورد القابل للجدولة", "schedulable-resources", hasFrontendScreen: false);
        registry.Register("resourceschedulingbooking.reservation", "ResourceSchedulingBooking", "Reservation", "الحجز", "reservations", hasFrontendScreen: false);
        registry.Register("resourceschedulingbooking.blackout", "ResourceSchedulingBooking", "Blackout", "فترة الإغلاق", "blackouts", hasFrontendScreen: false);
        registry.Register("resourceschedulingbooking.maintenance-block", "ResourceSchedulingBooking", "Maintenance Block", "فترة الصيانة", "maintenance-blocks", hasFrontendScreen: false);
        registry.Register("resourceschedulingbooking.availability-calendar", "ResourceSchedulingBooking", "Availability Calendar", "تقويم التوفر", "availability-calendars", hasFrontendScreen: false);
        registry.Register("resourceschedulingbooking.availability-exception", "ResourceSchedulingBooking", "Availability Exception", "استثناء التوفر", "availability-exceptions", hasFrontendScreen: false);
    }
}
