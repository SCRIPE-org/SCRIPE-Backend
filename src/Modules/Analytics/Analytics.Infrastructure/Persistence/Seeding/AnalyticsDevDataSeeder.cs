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
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AnalyticsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AnalyticsDbContext>();

        var yesterdayUtc = DateTime.UtcNow.Date.AddDays(-1);

        // ── 1. Analytics Events (Append-only immutable event stream) ──
        var events = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0000-anal-0000-000000000001"),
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
                IdempotencyKey = "ahly-seed-booking-event-01"
            },
            new
            {
                Id = Guid.Parse("33333333-0000-anal-0000-000000000001"),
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
                IdempotencyKey = "falcon-seed-booking-event-01"
            },
            new
            {
                Id = Guid.Parse("22222222-0000-anal-0000-000000000001"),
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
                IdempotencyKey = "city-seed-attendance-event-01"
            }
        };

        foreach (var ev in events)
        {
            var existing = await context.AnalyticsEvents.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == ev.Id, ct);
            if (existing == null)
            {
                var analyticsEvent = new AnalyticsEvent
                {
                    Id = ev.Id,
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
                    CreatedAt = ev.OccurredAt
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
                Id = Guid.Parse("11111111-0001-anal-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                EventName = "facility.booking.created",
                BucketDateUtc = yesterdayUtc,
                Count = 14L,
                ValueSum = 7000m,
                ValueMin = (decimal?)350m,
                ValueMax = (decimal?)800m,
                LastEventAt = yesterdayUtc.AddHours(22)
            },
            new
            {
                Id = Guid.Parse("11111111-0001-anal-0000-000000000002"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                EventName = "finance.invoice.issued",
                BucketDateUtc = yesterdayUtc,
                Count = 8L,
                ValueSum = 42500m,
                ValueMin = (decimal?)1200m,
                ValueMax = (decimal?)18500m,
                LastEventAt = yesterdayUtc.AddHours(18)
            },
            new
            {
                Id = Guid.Parse("33333333-0001-anal-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                EventName = "facility.booking.created",
                BucketDateUtc = yesterdayUtc,
                Count = 22L,
                ValueSum = 5500m,
                ValueMin = (decimal?)150m,
                ValueMax = (decimal?)400m,
                LastEventAt = yesterdayUtc.AddHours(21)
            },
            new
            {
                Id = Guid.Parse("22222222-0001-anal-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.CityTenantId,
                EventName = "academy.attendance.recorded",
                BucketDateUtc = yesterdayUtc,
                Count = 48L,
                ValueSum = 48m,
                ValueMin = (decimal?)1m,
                ValueMax = (decimal?)1m,
                LastEventAt = yesterdayUtc.AddHours(17)
            }
        };

        foreach (var dm in metrics)
        {
            var existing = await context.AnalyticsDailyMetrics.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == dm.Id, ct);
            if (existing == null)
            {
                var dailyMetric = new AnalyticsDailyMetric
                {
                    Id = dm.Id,
                    TenantId = dm.TenantId,
                    EventName = dm.EventName,
                    BucketDateUtc = dm.BucketDateUtc,
                    Count = dm.Count,
                    ValueSum = dm.ValueSum,
                    ValueMin = dm.ValueMin,
                    ValueMax = dm.ValueMax,
                    LastEventAt = dm.LastEventAt,
                    CreatedAt = dm.BucketDateUtc
                };
                await context.AnalyticsDailyMetrics.AddAsync(dailyMetric, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Analytics dev data seeding complete ✅");
    }
}
