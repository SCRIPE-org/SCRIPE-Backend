using Core.Application.Abstractions;

namespace ResourceSchedulingBooking.Application;

public sealed class ResourceSchedulingBookingEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("resourceschedulingbooking.schedulable-resource", "ResourceSchedulingBooking", "Schedulable Resource", "المورد القابل للجدولة", "schedulable-resources");
        registry.Register("resourceschedulingbooking.reservation", "ResourceSchedulingBooking", "Reservation", "الحجز", "reservations");
        registry.Register("resourceschedulingbooking.blackout", "ResourceSchedulingBooking", "Blackout", "فترة الإغلاق", "blackouts");
        registry.Register("resourceschedulingbooking.maintenance-block", "ResourceSchedulingBooking", "Maintenance Block", "فترة الصيانة", "maintenance-blocks");
    }
}
