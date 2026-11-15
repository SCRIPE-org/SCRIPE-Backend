using Core.Application.Abstractions;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Represents the ResourceSchedulingBookingEntityExistenceChecker type.
/// </summary>
public sealed class ResourceSchedulingBookingEntityExistenceChecker(
    ISchedulableResourceRepository schedulableResources,
    IReservationRepository reservations,
    IBlackoutRepository blackouts,
    IMaintenanceBlockRepository maintenanceBlocks,
    IAvailabilityCalendarRepository availabilityCalendars,
    IAvailabilityExceptionRepository availabilityExceptions
) : IEntityExistenceChecker
{
    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "venue.schedulable-resource",
        "venue.reservation",
        "venue.blackout",
        "venue.maintenance-block",
        "venue.availability-calendar",
        "venue.availability-exception",
        "resourceschedulingbooking.schedulable-resource",
        "resourceschedulingbooking.reservation",
        "resourceschedulingbooking.blackout",
        "resourceschedulingbooking.maintenance-block",
        "resourceschedulingbooking.availability-calendar",
        "resourceschedulingbooking.availability-exception",
    ];

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "venue.schedulable-resource" => await schedulableResources.GetByIdAsync(entityId, ct)
                is not null,
            "venue.reservation" => await reservations.GetByIdAsync(entityId, ct) is not null,
            "venue.blackout" => await blackouts.GetByIdAsync(entityId, ct) is not null,
            "venue.maintenance-block" => await maintenanceBlocks.GetByIdAsync(entityId, ct)
                is not null,
            "venue.availability-calendar" => await availabilityCalendars.GetByIdAsync(entityId, ct)
                is not null,
            "venue.availability-exception" => await availabilityExceptions.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "resourceschedulingbooking.schedulable-resource" =>
                await schedulableResources.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.reservation" => await reservations.GetByIdAsync(entityId, ct)
                is not null,
            "resourceschedulingbooking.blackout" => await blackouts.GetByIdAsync(entityId, ct)
                is not null,
            "resourceschedulingbooking.maintenance-block" => await maintenanceBlocks.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "resourceschedulingbooking.availability-calendar" =>
                await availabilityCalendars.GetByIdAsync(entityId, ct) is not null,
            "resourceschedulingbooking.availability-exception" =>
                await availabilityExceptions.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "venue.schedulable-resource" => (
                await schedulableResources.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "venue.reservation" => (await reservations.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "venue.blackout" => (await blackouts.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "venue.maintenance-block" => (
                await maintenanceBlocks.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "venue.availability-calendar" => (
                await availabilityCalendars.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "venue.availability-exception" => (
                await availabilityExceptions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.schedulable-resource" => (
                await schedulableResources.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.reservation" => (
                await reservations.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.blackout" => (
                await blackouts.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.maintenance-block" => (
                await maintenanceBlocks.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.availability-calendar" => (
                await availabilityCalendars.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "resourceschedulingbooking.availability-exception" => (
                await availabilityExceptions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
