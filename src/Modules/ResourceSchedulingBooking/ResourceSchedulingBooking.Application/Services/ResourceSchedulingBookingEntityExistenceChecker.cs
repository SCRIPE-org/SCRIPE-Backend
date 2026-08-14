using Core.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Services;

public sealed class ResourceSchedulingBookingEntityExistenceChecker(
    ISchedulableResourceRepository schedulableResources,
    IReservationRepository reservations,
    IBlackoutRepository blackouts,
    IMaintenanceBlockRepository maintenanceBlocks,
    IAvailabilityCalendarRepository availabilityCalendars,
    IAvailabilityExceptionRepository availabilityExceptions
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "resourceschedulingbooking.schedulable-resource",
        "resourceschedulingbooking.reservation",
        "resourceschedulingbooking.blackout",
        "resourceschedulingbooking.maintenance-block",
        "resourceschedulingbooking.availability-calendar",
        "resourceschedulingbooking.availability-exception",
    ];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "resourceschedulingbooking.schedulable-resource" => await schedulableResources.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.reservation" => await reservations.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.blackout" => await blackouts.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.maintenance-block" => await maintenanceBlocks.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.availability-calendar" => await availabilityCalendars.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.availability-exception" => await availabilityExceptions.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
