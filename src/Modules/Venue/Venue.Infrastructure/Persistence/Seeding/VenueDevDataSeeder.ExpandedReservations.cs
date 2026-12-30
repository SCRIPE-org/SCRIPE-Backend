using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedExpandedReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        Guid? scripeTenantId,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingReservations = await context
            .Reservations.IgnoreQueryFilters()
            .Where(r => r.ReservationNumber.StartsWith("RES-"))
            .ToDictionaryAsync(r => r.ReservationNumber, ct);

        var existingHolds = await context
            .BookingHolds.IgnoreQueryFilters()
            .Where(h => h.IdempotencyKey != null && h.IdempotencyKey.StartsWith("hold-"))
            .ToDictionaryAsync(h => h.IdempotencyKey!, ct);

        var now = DateTime.UtcNow;
        var today = now.Date;

        var newReservations = new List<Reservation>();
        var newHolds = new List<BookingHold>();

        int resourceIndex = 0;
        foreach (var (resCode, resource) in resources)
        {
            if (scripeTenantId.HasValue && resource.TenantId == scripeTenantId.Value)
                continue; // SCRIPE Demo Arena uses real SCRIPE demo contact IDs in VenueDevDataSeeder.ScripeDemo.cs

            resourceIndex++;
            var tenantId = resource.TenantId ?? DevSeedConstants.AhlyTenantId;
            bool isLiveInUse = (resourceIndex % 5) != 0;

            // Generate 50 slots per resource across lifecycles:
            // 0..24: Past Completed (25 slots)
            // 25..28: Past Cancelled (4 slots)
            // 29..30: Past Rejected (2 slots)
            // 31: Today live in-progress (CheckedIn on ~80% of courts) or active hold (Held)
            // 32..34: Today Confirmed upcoming non-overlapping
            // 35..36: Today Past completed earlier today
            // 37: Today Held with 15-min countdown
            // 38: Today Late night Confirmed
            // 39..45: Future Confirmed days 1-7 (7 slots)
            // 46..49: Future Requested days 8-12 (4 slots)

            for (int slot = 0; slot < 50; slot++)
            {
                var resNumber = $"RES-{resCode}-{slot + 1:D3}";

                var spec = ResolveExpandedSlotSpec(
                    resourceIndex,
                    slot,
                    isLiveInUse,
                    tenantId,
                    now,
                    today
                );
                var startUtc = spec.StartUtc;
                var endUtc = spec.EndUtc;
                var status = spec.Status;
                var custId = spec.CustomerId;
                var bookerId = spec.BookerId;
                var payerId = spec.PayerId;

                var holdKey = $"hold-{tenantId:N}-{resNumber}";

                if (existingReservations.TryGetValue(resNumber, out var existingRes))
                {
                    existingRes.RequestedStartUtc = startUtc;
                    existingRes.RequestedEndUtc = endUtc;
                    context.Entry(existingRes).Property(nameof(Reservation.Status)).CurrentValue =
                        status;

                    if (status == ReservationStatus.Held)
                    {
                        if (existingHolds.TryGetValue(holdKey, out var existingHold))
                        {
                            existingHold.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
                            existingHold.Status = BookingHoldStatus.Active;
                        }
                        else
                        {
                            newHolds.Add(
                                new BookingHold
                                {
                                    Id = Guid.NewGuid(),
                                    TenantId = tenantId,
                                    ReservationId = existingRes.Id,
                                    BookingRequestId = null,
                                    IdempotencyKey = holdKey,
                                    Status = BookingHoldStatus.Active,
                                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                                    CreatedAt = DateTime.UtcNow,
                                }
                            );
                        }
                    }
                    continue;
                }

                var res = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ReservationNumber = resNumber,
                    ResourceId = resource.Id,
                    RequestedStartUtc = startUtc,
                    RequestedEndUtc = endUtc,
                    Quantity = 1,
                    CustomerContactId = custId,
                    BookerContactId = bookerId,
                    PayerContactId = payerId,
                    CreatedAt = startUtc.AddDays(-7),
                };

                ApplyTargetReservationStatus(res, status);

                newReservations.Add(res);

                if (status == ReservationStatus.Held)
                {
                    newHolds.Add(
                        new BookingHold
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ReservationId = res.Id,
                            BookingRequestId = null,
                            IdempotencyKey = holdKey,
                            Status = BookingHoldStatus.Active,
                            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                            CreatedAt = DateTime.UtcNow,
                        }
                    );
                }
            }
        }

        if (newReservations.Count > 0)
        {
            await context.Reservations.AddRangeAsync(newReservations, ct);
        }
        if (newHolds.Count > 0)
        {
            await context.BookingHolds.AddRangeAsync(newHolds, ct);
        }
        await context.SaveChangesAsync(ct);
        logger.LogInformation(
            "Seeded/refreshed expanded multi-state reservations (new: {NewRes}, new holds: {NewHolds}) & synchronized active today slots ✅",
            newReservations.Count,
            newHolds.Count
        );
    }
}
