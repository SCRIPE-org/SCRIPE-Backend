using Core.Infrastructure.Architecture;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>Modular seeding operations for <see cref="VenueDevDataSeeder"/>.</summary>
public partial class VenueDevDataSeeder
{
    private static async Task SeedArabContractorsReservationsAsync(
        VenueDbContext context,
        Dictionary<string, SchedulableResource> resources,
        DateTime now,
        DateTime today,
        CancellationToken ct
    )
    {
        if (resources.TryGetValue("ACFC-PITCH-11V11", out var mainPitch))
        {
            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1001",
                mainPitch.Id,
                now.AddMinutes(-30),
                now.AddMinutes(60),
                DevSeedConstants.AcfcCoachAhmedHassanContactId,
                DevSeedConstants.AcfcCoachAhmedHassanContactId,
                DevSeedConstants.AcfcCoachAhmedHassanContactId,
                ReservationStatus.CheckedIn,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1002",
                mainPitch.Id,
                today.AddDays(1).AddHours(17),
                today.AddDays(1).AddHours(19),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "person",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "person",
                    81
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "person",
                    81
                ),
                ReservationStatus.Confirmed,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1003",
                mainPitch.Id,
                today.AddDays(-2).AddHours(18),
                today.AddDays(-2).AddHours(20),
                DevSeedConstants.AcfcCoachTarekContactId,
                DevSeedConstants.AcfcCoachTarekContactId,
                DevSeedConstants.AcfcCoachTarekContactId,
                ReservationStatus.Completed,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1004",
                mainPitch.Id,
                today.AddDays(3).AddHours(16),
                today.AddDays(3).AddHours(18),
                DevSeedConstants.AcfcCoachOmarContactId,
                DevSeedConstants.AcfcCoachOmarContactId,
                DevSeedConstants.AcfcCoachOmarContactId,
                ReservationStatus.Requested,
                ct
            );
        }

        if (resources.TryGetValue("ACFC-PITCH-7V7", out var pitch7v7))
        {
            await SeedHeldReservationWithHoldAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1005",
                pitch7v7.Id,
                today.AddDays(2).AddHours(19),
                today.AddDays(2).AddHours(20).AddMinutes(30),
                DevSeedConstants.AcfcCoachOmarContactId,
                DevSeedConstants.AcfcCoachOmarContactId,
                DevSeedConstants.AcfcCoachOmarContactId,
                "dev_hold_acfc_1005",
                ct
            );
        }

        if (resources.TryGetValue("ACFC-PADEL-1", out var padel1))
        {
            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1006",
                padel1.Id,
                today.AddDays(1).AddHours(20),
                today.AddDays(1).AddHours(21).AddMinutes(30),
                DevSeedConstants.AcfcCoachKarimContactId,
                DevSeedConstants.AcfcCoachKarimContactId,
                DevSeedConstants.AcfcCoachKarimContactId,
                ReservationStatus.Confirmed,
                ct
            );

            await SeedReservationAsync(
                context,
                DevSeedConstants.ArabContractorsTenantId,
                "RES-ACFC-1007",
                padel1.Id,
                today.AddDays(-1).AddHours(16),
                today.AddDays(-1).AddHours(17).AddMinutes(30),
                DevSeedConstants.AcfcCoachKarimContactId,
                DevSeedConstants.AcfcCoachKarimContactId,
                DevSeedConstants.AcfcCoachKarimContactId,
                ReservationStatus.Cancelled,
                ct
            );
        }
    }
}
