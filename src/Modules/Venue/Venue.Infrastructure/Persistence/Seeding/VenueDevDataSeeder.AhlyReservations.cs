using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedAhlyReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        DateTime now,
        DateTime today,
        CancellationToken ct
    )
    {
        if (resources.TryGetValue("PITCH-11V11", out var ahlyPitch))
        {
            // 1. Live Active In-Progress Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1001",
                ahlyPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                ReservationStatus.CheckedIn,
                ct
            );

            // 2. Future Confirmed Prime-Time Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1002",
                ahlyPitch.Id,
                today.AddDays(1).AddHours(19),
                today.AddDays(1).AddHours(21),
                DevSeedConstants.AthleteOmarContactId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.Confirmed,
                ct
            );

            // 3. Historical Completed Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1003",
                ahlyPitch.Id,
                today.AddDays(-3).AddHours(18),
                today.AddDays(-3).AddHours(20),
                new Guid("5b6c7d8e-9f01-4122-8334-b2c3d4e5f6a7"), // Shenawy
                new Guid("3a4b5c6d-7e8f-4011-9223-a1b2c3d4e5f6"), // Khatib
                new Guid("3a4b5c6d-7e8f-4011-9223-a1b2c3d4e5f6"),
                ReservationStatus.Completed,
                ct
            );

            // 4. Pending Booking Request
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1004",
                ahlyPitch.Id,
                today.AddDays(4).AddHours(16),
                today.AddDays(4).AddHours(18),
                new Guid("7c8d9e0f-1a23-4233-9445-c3d4e5f6a7b8"), // Ashour
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.Requested,
                ct
            );
        }

        if (resources.TryGetValue("SQUASH-GLASS", out var ahlySquash))
        {
            // 5. Confirmed Squash Semi-Final
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1005",
                ahlySquash.Id,
                today.AddDays(2).AddHours(18),
                today.AddDays(2).AddHours(19).AddMinutes(30),
                new Guid("3d4e5f6a-7b82-4788-9990-b8c9d0e1f2a3"), // Nouran Gohar
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"), // Hany Soliman
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                ReservationStatus.Confirmed,
                ct
            );

            // 6. Active Checkout Hold with 15-minute countdown!
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1006",
                ahlySquash.Id,
                today.AddDays(3).AddHours(20),
                today.AddDays(3).AddHours(21).AddMinutes(30),
                new Guid("2c3d4e5f-6a71-4677-8889-a7b8c9d0e1f2"), // Youssef Soliman
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                new Guid("1b2c3d4e-5f60-4566-9778-f6a7b8c9d0e1"),
                "dev_hold_ahly_1006",
                ct
            );
        }

        if (resources.TryGetValue("PADEL-ZAYED-1", out var zayedPadel))
        {
            // 7a. Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1009",
                zayedPadel.Id,
                now.AddMinutes(-40),
                now.AddMinutes(50),
                DevSeedConstants.AthleteOmarContactId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.CheckedIn,
                ct
            );

            // 7. Confirmed Padel Evening Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1007",
                zayedPadel.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21).AddMinutes(30),
                DevSeedConstants.AthleteOmarContactId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.Confirmed,
                ct
            );

            // 8. Cancelled Padel Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1008",
                zayedPadel.Id,
                today.AddDays(-1).AddHours(17),
                today.AddDays(-1).AddHours(18).AddMinutes(30),
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                ReservationStatus.Cancelled,
                ct
            );
        }

        if (resources.TryGetValue("PADEL-ZAYED-2", out var zayedPadel2))
        {
            // Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1010",
                zayedPadel2.Id,
                now.AddMinutes(-20),
                now.AddMinutes(70),
                new Guid("7c8d9e0f-1a23-4233-9445-c3d4e5f6a7b8"), // Ashour
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1011",
                zayedPadel2.Id,
                today.AddDays(1).AddHours(18),
                today.AddDays(1).AddHours(19).AddMinutes(30),
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        if (resources.TryGetValue("PITCH-7A-AHLY", out var zayedPitch7))
        {
            // Live In-Progress Match right now!
            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1012",
                zayedPitch7.Id,
                now.AddMinutes(-15),
                now.AddMinutes(75),
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.AhlyTenantId,
                "RES-AHLY-1013",
                zayedPitch7.Id,
                today.AddDays(1).AddHours(19),
                today.AddDays(1).AddHours(21),
                DevSeedConstants.AthleteOmarContactId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
    }
}
