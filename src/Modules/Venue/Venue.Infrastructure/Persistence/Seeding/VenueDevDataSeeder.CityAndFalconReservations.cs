using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedCityAndFalconReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        DateTime now,
        DateTime today,
        CancellationToken ct
    )
    {
        // MANCHESTER CITY FC GROUNDS RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("CITY-P1", out var cityPitch))
        {
            // 9a. Live Active Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2000",
                cityPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("7b8c9d0e-1f26-4122-9334-f2a3b4c5d6e7"), // Haaland
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"), // Pep
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"), // Etihad
                ReservationStatus.CheckedIn,
                ct
            );

            // 9. Confirmed First Team Tactical Training
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2001",
                cityPitch.Id,
                today.AddDays(1).AddHours(10),
                today.AddDays(1).AddHours(12),
                new Guid("6a7b8c9d-0e15-4011-8223-e1f2a3b4c5d6"), // De Bruyne
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"), // Pep
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"), // Etihad
                ReservationStatus.Confirmed,
                ct
            );

            // 10. Completed Premier Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2002",
                cityPitch.Id,
                today.AddDays(-4).AddHours(15),
                today.AddDays(-4).AddHours(17),
                new Guid("7b8c9d0e-1f26-4122-9334-f2a3b4c5d6e7"), // Haaland
                new Guid("8c9d0e1f-2a37-4233-8445-a3b4c5d6e7f8"),
                new Guid("1f2a3b4c-5d60-4566-9778-d6e7f8a9b0c1"),
                ReservationStatus.Completed,
                ct
            );
        }

        if (resources.TryGetValue("CITY-INDOOR-4G", out var cityIndoor))
        {
            // 11. Youth Academy Match (Leo Walker)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2003",
                cityIndoor.Id,
                today.AddDays(2).AddHours(16),
                today.AddDays(2).AddHours(18),
                new Guid("0e1f2a3b-4c59-4455-8667-c5d6e7f8a9b0"), // Leo Walker
                new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"), // Marcus Walker
                new Guid("9d0e1f2a-3b48-4344-9556-b4c5d6e7f8a9"),
                ReservationStatus.Confirmed,
                ct
            );

            // 12. Active Checkout Hold for City Grounds
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.CityTenantId,
                "RES-CITY-2004",
                cityIndoor.Id,
                today.AddDays(3).AddHours(18),
                today.AddDays(3).AddHours(20),
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                DevSeedConstants.CoachTarekContactId,
                "dev_hold_city_2004",
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // DESERT FALCONS CLUB RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("COURT-PADEL-1", out var falconCenterCourt))
        {
            // 13. Live In-Progress Exhibition Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3001",
                falconCenterCourt.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("3b4c5d6e-7f82-4788-9990-f8a9b0c1d2e3"), // Belasteguín
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"), // Rashid Al-Nuaimi
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                ReservationStatus.CheckedIn,
                ct
            );

            // 14. Confirmed Gold Series Pro Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3002",
                falconCenterCourt.Id,
                today.AddDays(1).AddHours(18),
                today.AddDays(1).AddHours(19).AddMinutes(30),
                new Guid("4c5d6e7f-8a93-4899-8001-a9b0c1d2e3f4"), // Paula Josemaría
                DevSeedConstants.CoachKarimContactId,
                DevSeedConstants.CoachKarimContactId,
                ReservationStatus.Confirmed,
                ct
            );

            // 15. Active Checkout Hold on Center Court
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3003",
                falconCenterCourt.Id,
                today.AddDays(2).AddHours(20),
                today.AddDays(2).AddHours(21).AddMinutes(30),
                DevSeedConstants.AthleteOmarContactId,
                DevSeedConstants.ParentFaroukContactId,
                DevSeedConstants.ParentFaroukContactId,
                "dev_hold_falcon_3003",
                ct
            );
        }

        if (resources.TryGetValue("TENNIS-CLAY-1", out var falconTennis))
        {
            // 16. Confirmed Tennis Clay Court Booking
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3004",
                falconTennis.Id,
                today.AddDays(1).AddHours(17),
                today.AddDays(1).AddHours(18).AddMinutes(30),
                new Guid("5d6e7f8a-9b04-4900-9112-b0c1d2e3f4a5"), // Mariam Al-Maktoum
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                new Guid("2a3b4c5d-6e71-4677-8889-e7f8a9b0c1d2"),
                ReservationStatus.Confirmed,
                ct
            );

            // 17. Requested Private Training
            await SeedReservationAsync(
                context,
                DevSeedConstants.FalconTenantId,
                "RES-FALCON-3005",
                falconTennis.Id,
                today.AddDays(3).AddHours(9),
                today.AddDays(3).AddHours(10).AddMinutes(30),
                DevSeedConstants.CoachKarimContactId,
                DevSeedConstants.CoachKarimContactId,
                DevSeedConstants.CoachKarimContactId,
                ReservationStatus.Requested,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
    }
}
