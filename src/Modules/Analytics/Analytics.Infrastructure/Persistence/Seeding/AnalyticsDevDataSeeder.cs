using Analytics.Domain.Entities;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Analytics.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Analytics module.
/// Seeds immutable operational events and pre-aggregated daily metrics across clubs.
/// </summary>
public class AnalyticsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Analytics";
    public int Order => 150;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("AnalyticsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var yesterdayUtc = DateTime.UtcNow.Date.AddDays(-1);

        // ── 1. Analytics Events (Append-only immutable event stream) ──
        var events = new[]
        {
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                EventName = "facility.booking.created",
                SourceModule = "Venue",
                SubjectEntityTypeKey = (string?)"venue.booking",
                SubjectEntityId = (Guid?)DevSeedConstants.AhlyMainFacilityId,
                ActorId = (Guid?)DevSeedConstants.AhlySuperAdminId,
                Value = (decimal?)500m,
                Unit = "EGP",
                PayloadJson = "{\"facility\":\"Natural Turf Pitch 1\",\"tier\":\"Enterprise\"}",
                OccurredAt = DateTime.UtcNow.AddHours(-12),
                IdempotencyKey = "ahly-seed-booking-event-01",
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                EventName = "facility.booking.created",
                SourceModule = "Venue",
                SubjectEntityTypeKey = (string?)"venue.booking",
                SubjectEntityId = (Guid?)DevSeedConstants.FalconRacquetFacilityId,
                ActorId = (Guid?)DevSeedConstants.FalconSuperAdminId,
                Value = (decimal?)250m,
                Unit = "AED",
                PayloadJson = "{\"facility\":\"Panoramic Padel Court 1\",\"tier\":\"Ultra\"}",
                OccurredAt = DateTime.UtcNow.AddHours(-10),
                IdempotencyKey = "falcon-seed-booking-event-01",
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.CityTenantId,
                EventName = "academy.attendance.recorded",
                SourceModule = "Academy",
                SubjectEntityTypeKey = (string?)"academy.session",
                SubjectEntityId = (Guid?)DevSeedConstants.CityPitchFacilityId,
                ActorId = (Guid?)DevSeedConstants.CoachTarekStaffId,
                Value = (decimal?)18m,
                Unit = "athletes",
                PayloadJson = "{\"coach\":\"Coach Tarek\",\"sessionType\":\"Tactical Drills\"}",
                OccurredAt = DateTime.UtcNow.AddHours(-14),
                IdempotencyKey = "city-seed-attendance-event-01",
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.ArabContractorsTenantId,
                EventName = "facility.booking.created",
                SourceModule = "Venue",
                SubjectEntityTypeKey = (string?)"venue.booking",
                SubjectEntityId = (Guid?)DevSeedConstants.ArabContractorsStadiumFacilityId,
                ActorId = (Guid?)DevSeedConstants.ArabContractorsSuperAdminId,
                Value = (decimal?)950m,
                Unit = "EGP",
                PayloadJson = "{\"facility\":\"Othman Ahmed Othman Stadium 11v11 Pitch\",\"tier\":\"Enterprise\"}",
                OccurredAt = DateTime.UtcNow.AddHours(-6),
                IdempotencyKey = "acfc-seed-booking-event-01",
            },
        };

        foreach (var ev in events)
        {
            var existing = await context
                .AnalyticsEvents.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.IdempotencyKey == ev.IdempotencyKey, ct);
            if (existing == null)
            {
                var analyticsEvent = new AnalyticsEvent
                {
                    Id = Guid.NewGuid(),
                    TenantId = ev.TenantId,
                    EventName = ev.EventName,
                    SchemaVersion = 1,
                    SourceModule = ev.SourceModule,
                    SubjectEntityTypeKey = ev.SubjectEntityTypeKey,
                    SubjectEntityId = ev.SubjectEntityId,
                    ActorId = ev.ActorId,
                    Value = ev.Value,
                    Unit = ev.Unit,
                    PayloadJson = ev.PayloadJson,
                    OccurredAt = ev.OccurredAt,
                    IdempotencyKey = ev.IdempotencyKey,
                    CreatedAt = ev.OccurredAt,
                };
                await context.AnalyticsEvents.AddAsync(analyticsEvent, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 2. Analytics Daily Metrics (Operational pre-aggregated read projections) ──
        var metrics = new[]
        {
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                EventName = "facility.booking.created",
                BucketDateUtc = yesterdayUtc,
                Count = 14L,
                ValueSum = 7000m,
                ValueMin = (decimal?)350m,
                ValueMax = (decimal?)800m,
                LastEventAt = yesterdayUtc.AddHours(22),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                EventName = "finance.invoice.issued",
                BucketDateUtc = yesterdayUtc,
                Count = 8L,
                ValueSum = 42500m,
                ValueMin = (decimal?)1200m,
                ValueMax = (decimal?)18500m,
                LastEventAt = yesterdayUtc.AddHours(18),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                EventName = "facility.booking.created",
                BucketDateUtc = yesterdayUtc,
                Count = 22L,
                ValueSum = 5500m,
                ValueMin = (decimal?)150m,
                ValueMax = (decimal?)400m,
                LastEventAt = yesterdayUtc.AddHours(21),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.CityTenantId,
                EventName = "academy.attendance.recorded",
                BucketDateUtc = yesterdayUtc,
                Count = 48L,
                ValueSum = 48m,
                ValueMin = (decimal?)1m,
                ValueMax = (decimal?)1m,
                LastEventAt = yesterdayUtc.AddHours(17),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.ArabContractorsTenantId,
                EventName = "facility.booking.created",
                BucketDateUtc = yesterdayUtc,
                Count = 18L,
                ValueSum = 17100m,
                ValueMin = (decimal?)450m,
                ValueMax = (decimal?)1500m,
                LastEventAt = yesterdayUtc.AddHours(22),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.ArabContractorsTenantId,
                EventName = "finance.invoice.issued",
                BucketDateUtc = yesterdayUtc,
                Count = 12L,
                ValueSum = 38400m,
                ValueMin = (decimal?)950m,
                ValueMax = (decimal?)9500m,
                LastEventAt = yesterdayUtc.AddHours(19),
            },
        };

        foreach (var dm in metrics)
        {
            var existing = await context
                .AnalyticsDailyMetrics.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x =>
                        x.TenantId == dm.TenantId
                        && x.EventName == dm.EventName
                        && x.BucketDateUtc == dm.BucketDateUtc,
                    ct
                );
            if (existing == null)
            {
                var dailyMetric = new AnalyticsDailyMetric
                {
                    Id = Guid.NewGuid(),
                    TenantId = dm.TenantId,
                    EventName = dm.EventName,
                    BucketDateUtc = dm.BucketDateUtc,
                    Count = dm.Count,
                    ValueSum = dm.ValueSum,
                    ValueMin = dm.ValueMin,
                    ValueMax = dm.ValueMax,
                    LastEventAt = dm.LastEventAt,
                    CreatedAt = dm.BucketDateUtc,
                };
                await context.AnalyticsDailyMetrics.AddAsync(dailyMetric, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Analytics dev data seeding complete ✅");
    }
}
