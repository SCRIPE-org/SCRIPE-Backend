using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var today = now.Date;

        await SeedAhlyReservationsAsync(context, resources, now, today, ct);
        await SeedCityAndFalconReservationsAsync(context, resources, now, today, ct);
        await SeedApexAndCommunityReservationsAsync(context, resources, now, today, ct);
        await SeedArabContractorsReservationsAsync(context, resources, now, today, ct);

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded multi-state reservations across all operational tenants");
    }

    private static async Task SeedReservationAsync(
        VenueDbContext context,
        Guid tenantId,
        string resNumber,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid customerId,
        Guid bookerId,
        Guid payerId,
        ReservationStatus targetStatus,
        CancellationToken ct
    )
    {
        var existing = await context
            .Reservations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ReservationNumber == resNumber, ct);
        if (existing != null)
        {
            existing.RequestedStartUtc = startUtc;
            existing.RequestedEndUtc = endUtc;
            context.Entry(existing).Property(nameof(Reservation.Status)).CurrentValue =
                targetStatus;
            return;
        }

        var res = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = resNumber,
            ResourceId = resourceId,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = 1,
            CustomerContactId = customerId,
            BookerContactId = bookerId,
            PayerContactId = payerId,
            CreatedAt = DateTime.UtcNow.AddDays(-5),
        };

        // Transition through legitimate lifecycle path
        switch (targetStatus)
        {
            case ReservationStatus.Draft:
                break;
            case ReservationStatus.Requested:
                res.TransitionTo(ReservationStatus.Requested);
                break;
            case ReservationStatus.Held:
                res.TransitionTo(ReservationStatus.Held);
                break;
            case ReservationStatus.Confirmed:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                break;
            case ReservationStatus.CheckedIn:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                res.TransitionTo(ReservationStatus.CheckedIn);
                break;
            case ReservationStatus.Completed:
                res.TransitionTo(ReservationStatus.Held);
                res.TransitionTo(ReservationStatus.Confirmed);
                res.TransitionTo(ReservationStatus.CheckedIn);
                res.TransitionTo(ReservationStatus.Completed);
                break;
            case ReservationStatus.Cancelled:
                res.TransitionTo(ReservationStatus.Cancelled);
                break;
            case ReservationStatus.Rejected:
                res.TransitionTo(ReservationStatus.Requested);
                res.TransitionTo(ReservationStatus.Rejected);
                break;
            default:
                break;
        }

        await context.Reservations.AddAsync(res, ct);
    }

    private static async Task SeedHeldReservationWithHoldAsync(
        VenueDbContext context,
        Guid tenantId,
        string resNumber,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        Guid customerId,
        Guid bookerId,
        Guid payerId,
        string holdKey,
        CancellationToken ct
    )
    {
        var existing = await context
            .Reservations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ReservationNumber == resNumber, ct);
        Guid reservationId;
        if (existing != null)
        {
            existing.RequestedStartUtc = startUtc;
            existing.RequestedEndUtc = endUtc;
            context.Entry(existing).Property(nameof(Reservation.Status)).CurrentValue =
                ReservationStatus.Held;
            reservationId = existing.Id;
        }
        else
        {
            reservationId = Guid.NewGuid();
            var res = new Reservation
            {
                Id = reservationId,
                TenantId = tenantId,
                ReservationNumber = resNumber,
                ResourceId = resourceId,
                RequestedStartUtc = startUtc,
                RequestedEndUtc = endUtc,
                Quantity = 1,
                CustomerContactId = customerId,
                BookerContactId = bookerId,
                PayerContactId = payerId,
                CreatedAt = DateTime.UtcNow,
            };
            res.TransitionTo(ReservationStatus.Held);
            await context.Reservations.AddAsync(res, ct);
        }

        var existingHold = await context
            .BookingHolds.IgnoreQueryFilters()
            .FirstOrDefaultAsync(h => h.IdempotencyKey == holdKey, ct);
        if (existingHold != null)
        {
            existingHold.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            existingHold.Status = BookingHoldStatus.Active;
        }
        else
        {
            await context.BookingHolds.AddAsync(
                new BookingHold
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ReservationId = reservationId,
                    IdempotencyKey = holdKey,
                    Status = BookingHoldStatus.Active,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                    CreatedAt = DateTime.UtcNow,
                },
                ct
            );
        }
    }
}
