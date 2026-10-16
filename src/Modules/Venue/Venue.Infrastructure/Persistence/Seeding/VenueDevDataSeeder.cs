using Core.Domain.Primitives;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Venue module.
/// Seeds venue profiles, physical facilities, schedulable resources (pitches, courts, lanes),
/// booking reservations across states, active booking holds, and maintenance blackouts.
/// </summary>
public class VenueDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Venue";
    public int Order => 50;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("VenueDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<VenueDbContext>();

        var venueConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                VenueCode = "AHLY-MAIN",
                VenueName = "Al-Ahly Olympic Venue Campus / المقر الأولمبي بالجزيرة",
                FacilityId = DevSeedConstants.AhlyMainFacilityId,
                FacilityCode = "STAD-01",
                FacilityName = "Main Stadium Pitch & Track / الملعب الرئيسي الأولمبي",
                ResourceCode = "PITCH-11V11",
                ResourceName = "Pitch 1 (11v11 FIFA Grade Natural Turf)",
                KindCode = "Pitch",
                TimeZone = "Africa/Cairo"
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                SiteId = DevSeedConstants.CityMainSiteId,
                VenueCode = "CITY-MAIN",
                VenueName = "Etihad Performance Pitch Grounds",
                FacilityId = DevSeedConstants.CityPitchFacilityId,
                FacilityCode = "PITCH-A",
                FacilityName = "Elite Performance Pitch A",
                ResourceCode = "CITY-P1",
                ResourceName = "City Match Pitch 1",
                KindCode = "Pitch",
                TimeZone = "Europe/London"
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SiteId = DevSeedConstants.FalconMainSiteId,
                VenueCode = "FALCON-MAIN",
                VenueName = "Falcons Racquet & Padel Park",
                FacilityId = DevSeedConstants.FalconRacquetFacilityId,
                FacilityCode = "PADEL-HUB",
                FacilityName = "Panoramic Padel Courts Pavilion",
                ResourceCode = "COURT-PADEL-1",
                ResourceName = "Padel Panoramic Court 1",
                KindCode = "Court",
                TimeZone = "Asia/Dubai"
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                SiteId = DevSeedConstants.ApexMainSiteId,
                VenueCode = "APEX-MAIN",
                VenueName = "Apex Champions Aquatic & Fitness Center",
                FacilityId = DevSeedConstants.ApexAquaticsFacilityId,
                FacilityCode = "POOL-01",
                FacilityName = "Olympic 50m Competition Pool",
                ResourceCode = "LANE-COMP-1",
                ResourceName = "Olympic Pool Lane 1-4",
                KindCode = "Lane",
                TimeZone = "America/Chicago"
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                SiteId = DevSeedConstants.CommunityMainSiteId,
                VenueCode = "COMMUNITY-MAIN",
                VenueName = "Alexandria Community Sports Fields",
                FacilityId = DevSeedConstants.CommunityHubFacilityId,
                FacilityCode = "COMM-01",
                FacilityName = "Multi-Purpose Grass Turf",
                ResourceCode = "COMM-PITCH",
                ResourceName = "Community Field 1",
                KindCode = "Pitch",
                TimeZone = "Africa/Cairo"
            }
        };

        var createdResources = new Dictionary<Guid, SchedulableResource>();

        foreach (var vc in venueConfigs)
        {
            // 1. Venue Profile
            var venue = await context.VenueProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(v => v.SiteId == vc.SiteId, ct);
            if (venue == null)
            {
                venue = new VenueProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = vc.TenantId,
                    SiteId = vc.SiteId,
                    Code = vc.VenueCode,
                    Name = vc.VenueName,
                    Description = $"Operational venue profile for site {vc.SiteId}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.VenueProfiles.AddAsync(venue, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Physical Facility
            var facility = await context.Facilities.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == vc.FacilityId, ct);
            if (facility == null)
            {
                facility = new Facility
                {
                    Id = vc.FacilityId,
                    TenantId = vc.TenantId,
                    VenueProfileId = venue.Id,
                    Code = vc.FacilityCode,
                    Name = vc.FacilityName,
                    Description = $"Physical facility under venue {vc.VenueCode}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.Facilities.AddAsync(facility, ct);
                await context.SaveChangesAsync(ct);
            }

            // 3. Facility Resource Profile
            var resProfile = await context.FacilityResourceProfiles
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.FacilityId == facility.Id && p.Code == vc.ResourceCode, ct);

            if (resProfile == null)
            {
                resProfile = new FacilityResourceProfile
                {
                    Id = Guid.NewGuid(),
                    TenantId = vc.TenantId,
                    FacilityId = facility.Id,
                    Code = vc.ResourceCode,
                    Name = vc.ResourceName,
                    ResourceKindCode = vc.KindCode,
                    Description = $"Resource profile for {vc.ResourceName}",
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.FacilityResourceProfiles.AddAsync(resProfile, ct);
                await context.SaveChangesAsync(ct);
            }

            // 4. Schedulable Resource
            var schedResource = await context.SchedulableResources
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(r => r.FacilityResourceProfileId == resProfile.Id, ct);

            if (schedResource == null)
            {
                schedResource = new SchedulableResource
                {
                    Id = Guid.NewGuid(),
                    TenantId = vc.TenantId,
                    FacilityResourceProfileId = resProfile.Id,
                    Name = vc.ResourceName,
                    Description = $"Schedulable bookable resource {vc.ResourceName}",
                    UnitCount = 1,
                    PublicationStatus = PublicationStatus.Published,
                    PublishedAtUtc = DateTime.UtcNow.AddMonths(-6),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.SchedulableResources.AddAsync(schedResource, ct);
                await context.SaveChangesAsync(ct);
            }

            // 4b. Availability Calendar & Weekly Windows
            var cal = await context.AvailabilityCalendars.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.ResourceId == schedResource.Id, ct);
            if (cal == null)
            {
                cal = new AvailabilityCalendar
                {
                    Id = Guid.NewGuid(),
                    TenantId = vc.TenantId,
                    ResourceId = schedResource.Id,
                    TimeZoneId = vc.TimeZone,
                    EffectiveFrom = DateTime.UtcNow.AddYears(-1),
                    EffectiveTo = null,
                    Status = AvailabilityCalendarStatus.Active,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9)
                };
                await context.AvailabilityCalendars.AddAsync(cal, ct);
                await context.SaveChangesAsync(ct);

                var days = new[]
                {
                    DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                    DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
                };

                foreach (var day in days)
                {
                    var win = new AvailabilityWindow
                    {
                        Id = Guid.NewGuid(),
                        TenantId = vc.TenantId,
                        ResourceId = schedResource.Id,
                        AvailabilityCalendarId = cal.Id,
                        DayOfWeek = day,
                        StartLocal = new TimeOnly(8, 0),
                        EndLocal = new TimeOnly(23, 0),
                        CreatedAt = DateTime.UtcNow.AddMonths(-9)
                    };
                    await context.AvailabilityWindows.AddAsync(win, ct);
                }
                await context.SaveChangesAsync(ct);
            }

            createdResources[vc.TenantId] = schedResource;
        }

        // ── 5. Seed Reservations across Lifecycle States ──────────────────────
        await SeedReservationsAsync(context, createdResources, logger, ct);

        // ── 6. Seed Blackouts & Maintenance Blocks ─────────────────────────────
        await SeedBlackoutsAndMaintenanceAsync(context, createdResources, logger, ct);

        logger.LogInformation("Venue dev test data seeding completed successfully ✅");
    }

    private static async Task SeedReservationsAsync(
        VenueDbContext context,
        Dictionary<Guid, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        // AHLY Reservations
        if (resources.TryGetValue(DevSeedConstants.AhlyTenantId, out var ahlyResource))
        {
            // Past Completed Booking
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-AHLY-1001", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    ReservationNumber = "RES-AHLY-1001",
                    ResourceId = ahlyResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(-5).Date.AddHours(18),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(-5).Date.AddHours(20),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.CoachTarekPartyId,
                    BookerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    CreatedAt = DateTime.UtcNow.AddDays(-6)
                };
                reservation.TransitionTo(ReservationStatus.Requested);
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                reservation.TransitionTo(ReservationStatus.CheckedIn);
                reservation.TransitionTo(ReservationStatus.Completed);
                await context.Reservations.AddAsync(reservation, ct);
            }

            // Future Confirmed Booking
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-AHLY-1002", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    ReservationNumber = "RES-AHLY-1002",
                    ResourceId = ahlyResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(19),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(21),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.AthleteOmarPartyId,
                    BookerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                await context.Reservations.AddAsync(reservation, ct);
            }

            // In-Review Booking
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-AHLY-1003", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    ReservationNumber = "RES-AHLY-1003",
                    ResourceId = ahlyResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(4).Date.AddHours(16),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(4).Date.AddHours(18),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.AthleteOmarPartyId,
                    BookerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    CreatedAt = DateTime.UtcNow.AddHours(-2)
                };
                reservation.TransitionTo(ReservationStatus.Requested);
                await context.Reservations.AddAsync(reservation, ct);
            }
        }

        // CITY Reservations (Coach Tarek coaching at City)
        if (resources.TryGetValue(DevSeedConstants.CityTenantId, out var cityResource))
        {
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-CITY-2001", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    ReservationNumber = "RES-CITY-2001",
                    ResourceId = cityResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(10),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(12),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.CoachTarekPartyId,
                    BookerPartyId = DevSeedConstants.CoachTarekPartyId,
                    PayerPartyId = DevSeedConstants.CoachTarekPartyId,
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                await context.Reservations.AddAsync(reservation, ct);
            }
        }

        // FALCON Reservations & Active Hold
        if (resources.TryGetValue(DevSeedConstants.FalconTenantId, out var falconResource))
        {
            // Confirmed Padel Match
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-FALCON-3001", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    ReservationNumber = "RES-FALCON-3001",
                    ResourceId = falconResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(18),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(19).AddMinutes(30),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.CoachKarimPartyId,
                    BookerPartyId = DevSeedConstants.CoachKarimPartyId,
                    PayerPartyId = DevSeedConstants.CoachKarimPartyId,
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                await context.Reservations.AddAsync(reservation, ct);
            }

            // Active Hold (Reservation in checkout state with countdown)
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-FALCON-3002", ct))
            {
                var heldResId = Guid.NewGuid();
                var reservation = new Reservation
                {
                    Id = heldResId,
                    TenantId = DevSeedConstants.FalconTenantId,
                    ReservationNumber = "RES-FALCON-3002",
                    ResourceId = falconResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(20),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(21).AddMinutes(30),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.AthleteOmarPartyId,
                    BookerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                    CreatedAt = DateTime.UtcNow
                };
                reservation.TransitionTo(ReservationStatus.Held);
                await context.Reservations.AddAsync(reservation, ct);

                await context.BookingHolds.AddAsync(new BookingHold
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    ReservationId = heldResId,
                    IdempotencyKey = "dev_hold_falcon_3002",
                    Status = BookingHoldStatus.Active,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                    CreatedAt = DateTime.UtcNow
                }, ct);
            }
        }

        // APEX Reservations (Dr. Sarah Jenkins booking pool lane)
        if (resources.TryGetValue(DevSeedConstants.ApexTenantId, out var apexResource))
        {
            if (!await context.Reservations.IgnoreQueryFilters().AnyAsync(r => r.ReservationNumber == "RES-APEX-4001", ct))
            {
                var reservation = new Reservation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.ApexTenantId,
                    ReservationNumber = "RES-APEX-4001",
                    ResourceId = apexResource.Id,
                    RequestedStartUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(7),
                    RequestedEndUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(9),
                    Quantity = 1,
                    CustomerPartyId = DevSeedConstants.PhysioSarahPartyId,
                    BookerPartyId = DevSeedConstants.PhysioSarahPartyId,
                    PayerPartyId = DevSeedConstants.PhysioSarahPartyId,
                    CreatedAt = DateTime.UtcNow.AddDays(-3)
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                await context.Reservations.AddAsync(reservation, ct);
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded multi-state reservations and active checkout holds");
    }

    private static async Task SeedBlackoutsAndMaintenanceAsync(
        VenueDbContext context,
        Dictionary<Guid, SchedulableResource> resources,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (resources.TryGetValue(DevSeedConstants.AhlyTenantId, out var ahlyResource))
        {
            if (!await context.MaintenanceBlocks.IgnoreQueryFilters().AnyAsync(m => m.ResourceId == ahlyResource.Id, ct))
            {
                await context.MaintenanceBlocks.AddAsync(new MaintenanceBlock
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    ResourceId = ahlyResource.Id,
                    StartUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(6),
                    EndUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(10),
                    TimeZoneId = "Africa/Cairo",
                    HardBlock = true,
                    Reason = "FIFA turf aeration and seasonal irrigation system testing",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                }, ct);
            }
        }

        if (resources.TryGetValue(DevSeedConstants.FalconTenantId, out var falconResource))
        {
            if (!await context.Blackouts.IgnoreQueryFilters().AnyAsync(b => b.ResourceId == falconResource.Id, ct))
            {
                await context.Blackouts.AddAsync(new Blackout
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    ResourceId = falconResource.Id,
                    StartUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(8),
                    EndUtc = DateTime.UtcNow.AddDays(5).Date.AddHours(12),
                    TimeZoneId = "Asia/Dubai",
                    HardBlock = false,
                    Reason = "Panoramic tempered glass structural inspection and LED recalibration",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                }, ct);
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded venue maintenance blocks and operational blackouts");
    }
}
