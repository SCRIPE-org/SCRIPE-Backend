using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedApexAndCommunityReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        DateTime now,
        DateTime today,
        CancellationToken ct
    )
    {
        // APEX CHAMPIONS CENTER RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("LANE-COMP-1", out var apexLanes))
        {
            // 18. Live Morning Swim (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4001",
                apexLanes.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("9b0c1d2e-3f48-4344-9556-f4a5b6c7d8e9"), // Michael Foster
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"), // Coach Bob
                new Guid("3f4a5b6c-7d82-4788-9990-d8e9f0a1b2c3"), // Speedo
                ReservationStatus.CheckedIn,
                ct
            );

            // 19. Confirmed Distance Training Session
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4002",
                apexLanes.Id,
                today.AddDays(1).AddHours(8),
                today.AddDays(1).AddHours(10),
                new Guid("0c1d2e3f-4a59-4455-8667-a5b6c7d8e9f0"), // Katie Ledecky
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"),
                new Guid("8a9b0c1d-2e37-4233-8445-e3f4a5b6c7d8"),
                ReservationStatus.Confirmed,
                ct
            );

            // 20. Physio Sarah Jenkins Hydro Rehabilitation
            await SeedReservationAsync(
                context,
                DevSeedConstants.ApexTenantId,
                "RES-APEX-4003",
                apexLanes.Id,
                today.AddDays(2).AddHours(14),
                today.AddDays(2).AddHours(15).AddMinutes(30),
                DevSeedConstants.PhysioSarahContactId,
                DevSeedConstants.PhysioSarahContactId,
                DevSeedConstants.PhysioSarahContactId,
                ReservationStatus.Confirmed,
                ct
            );
        }

        // ─────────────────────────────────────────────────────────────────────
        // ALEXANDRIA COMMUNITY SPORTS RESERVATIONS
        // ─────────────────────────────────────────────────────────────────────
        if (resources.TryGetValue("COMM-PITCH", out var commPitch))
        {
            // 21a. Live Community Championship Match (CheckedIn right now!)
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5000",
                commPitch.Id,
                now.AddMinutes(-35),
                now.AddMinutes(55),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("4a5b6c7d-8e93-4899-8001-e9f0a1b2c3d4"), // El-Hadary
                new Guid("8e9f0a1b-2c37-4233-8445-c3d4e5f6a7b8"), // Foundation
                ReservationStatus.CheckedIn,
                ct
            );

            // 21. Confirmed Community Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5001",
                commPitch.Id,
                today.AddDays(1).AddHours(16),
                today.AddDays(1).AddHours(18),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("4a5b6c7d-8e93-4899-8001-e9f0a1b2c3d4"), // El-Hadary
                new Guid("8e9f0a1b-2c37-4233-8445-c3d4e5f6a7b8"), // Foundation
                ReservationStatus.Confirmed,
                ct
            );

            // 22. Completed Youth League Match
            await SeedReservationAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5002",
                commPitch.Id,
                today.AddDays(-2).AddHours(17),
                today.AddDays(-2).AddHours(19),
                new Guid("7d8e9f0a-1b26-4122-9334-b2c3d4e5f6a7"), // Nour Said
                new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"), // Kareem Said
                new Guid("6c7d8e9f-0a15-4011-8223-a1b2c3d4e5f6"),
                ReservationStatus.Completed,
                ct
            );
        }

        if (resources.TryGetValue("COMM-5A-A", out var comm5A))
        {
            // 23. Active Checkout Hold for 5-a-side Pitch
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.CommunityTenantId,
                "RES-COMM-5003",
                comm5A.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"), // Mostafa Gamal
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"),
                new Guid("5b6c7d8e-9f04-4900-9112-f0a1b2c3d4e5"),
                "dev_hold_comm_5003",
                ct
            );
        }
    }
}
