using Core.Infrastructure.Architecture;
using Integrations.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Integrations.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Integrations module.
/// Seeds machine-to-machine scoped API keys, usage metrics, and webhook subscriptions.
/// </summary>
public class IntegrationsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Integrations";
    public int Order => 160;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("IntegrationsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();

        // ── 1. Integrations ──
        var integrations = new[]
        {
            new
            {
                Name = "Scripe Partner Ecosystem Bridge",
                Description = "Machine-to-machine API gateway connecting partner mobile apps and IoT scoreboards",
            },
            new
            {
                Name = "External Webhook Notification Dispatcher",
                Description = "High-throughput HMAC-SHA256 signed event webhook bridge",
            },
        };

        foreach (var ig in integrations)
        {
            var existing = await context
                .Integrations.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.Name == ig.Name, ct);
            if (existing == null)
            {
                var integration = new Integration
                {
                    Id = Guid.NewGuid(),
                    Name = ig.Name,
                    Description = ig.Description,
                    CreatedAt = DateTime.UtcNow.AddDays(-15),
                };
                await context.Integrations.AddAsync(integration, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 2. Api Keys ──
        var apiKeyConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Name = "Ahly Mobile App Partner Key",
                Description = "Used by Ahly external mobile partner for facility schedules and booking feeds",
                Prefix = "scr_live",
                KeyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                Scopes = "venue.read,facility.read,booking.create",
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddMonths(12),
                RevokedAt = (DateTime?)null,
                RateLimitPerMinute = (int?)120,
                BurstAllowancePercent = (int?)25,
                MonthlyQuota = (int?)50000,
                QuotaResetDay = 1,
                AlertThresholdPercent = 80,
                TotalHits = 1450L,
                TotalSuccessHits = 1432L,
                TotalFailureHits = 18L,
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-15),
                LastUsedFromIp = "197.38.45.12",
                Environment = ApiKeyEnvironment.Production,
                UseCase = "mobile_app",
                IconKey = "smartphone",
                IconColor = "sky",
                OwnerUserId = (Guid?)DevSeedConstants.AhlySuperUserId,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = true,
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Name = "Falcon Padel Live Scoreboard Key",
                Description = "Machine-to-machine key for court-side digital scoreboards and court monitors",
                Prefix = "scr_live",
                KeyHash = "ca978112ca1bbdcafac231b39a23dc4da786eff8147c4e72b9807785afee48bb",
                Scopes = "venue.read,court.read,booking.read",
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddMonths(6),
                RevokedAt = (DateTime?)null,
                RateLimitPerMinute = (int?)60,
                BurstAllowancePercent = (int?)15,
                MonthlyQuota = (int?)20000,
                QuotaResetDay = 1,
                AlertThresholdPercent = 80,
                TotalHits = 3820L,
                TotalSuccessHits = 3815L,
                TotalFailureHits = 5L,
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-5),
                LastUsedFromIp = "185.12.98.24",
                Environment = ApiKeyEnvironment.Production,
                UseCase = "system_integration",
                IconKey = "server",
                IconColor = "lime",
                OwnerUserId = (Guid?)null,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = false,
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Name = "Legacy Timing System Key (Revoked)",
                Description = "Retired integration key for legacy swimming touchpads",
                Prefix = "scr_test",
                KeyHash = "4e07408562bedb8b60ce05c1decfe3ad16b72230967de01f640b7e4729b49fce",
                Scopes = "aquatics.read",
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddDays(90),
                RevokedAt = (DateTime?)DateTime.UtcNow.AddDays(-30),
                RateLimitPerMinute = (int?)30,
                BurstAllowancePercent = (int?)0,
                MonthlyQuota = (int?)5000,
                QuotaResetDay = 1,
                AlertThresholdPercent = 80,
                TotalHits = 120L,
                TotalSuccessHits = 100L,
                TotalFailureHits = 20L,
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddDays(-31),
                LastUsedFromIp = "41.233.102.5",
                Environment = ApiKeyEnvironment.Development,
                UseCase = "testing",
                IconKey = "flask-conical",
                IconColor = "amber",
                OwnerUserId = (Guid?)null,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = false,
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Name = "ACFC Stadium Turnstile & Academy Partner Key",
                Description = "API key for Arab Contractors FC pitch turnstiles and mobile academy portal",
                Prefix = "scr_live",
                KeyHash = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08",
                Scopes = "venue.read,facility.read,booking.create",
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddMonths(12),
                RevokedAt = (DateTime?)null,
                RateLimitPerMinute = (int?)120,
                BurstAllowancePercent = (int?)25,
                MonthlyQuota = (int?)50000,
                QuotaResetDay = 1,
                AlertThresholdPercent = 80,
                TotalHits = 820L,
                TotalSuccessHits = 815L,
                TotalFailureHits = 5L,
                LastUsedAt = (DateTime?)DateTime.UtcNow.AddMinutes(-10),
                LastUsedFromIp = "197.45.22.18",
                Environment = ApiKeyEnvironment.Production,
                UseCase = "connector",
                IconKey = "plug",
                IconColor = "violet",
                OwnerUserId = (Guid?)null,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = true,
            },
        };

        foreach (var ak in apiKeyConfigs)
        {
            var existing = await context
                .ApiKeys.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.TenantId == ak.TenantId && x.Name == ak.Name, ct);
            if (existing == null)
            {
                var apiKey = new ApiKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = ak.TenantId,
                    Name = ak.Name,
                    Description = ak.Description,
                    Prefix = ak.Prefix,
                    KeyHash = ak.KeyHash,
                    Scopes = ak.Scopes,
                    ExpiresAt = ak.ExpiresAt,
                    RevokedAt = ak.RevokedAt,
                    RateLimitPerMinute = ak.RateLimitPerMinute,
                    BurstAllowancePercent = ak.BurstAllowancePercent,
                    MonthlyQuota = ak.MonthlyQuota,
                    QuotaResetDay = ak.QuotaResetDay,
                    AlertThresholdPercent = ak.AlertThresholdPercent,
                    TotalHits = ak.TotalHits,
                    TotalSuccessHits = ak.TotalSuccessHits,
                    TotalFailureHits = ak.TotalFailureHits,
                    LastUsedAt = ak.LastUsedAt,
                    LastUsedFromIp = ak.LastUsedFromIp,
                    Environment = ak.Environment,
                    UseCase = ak.UseCase,
                    IconKey = ak.IconKey,
                    IconColor = ak.IconColor,
                    OwnerUserId = ak.OwnerUserId,
                    NotifyOnExpiry = ak.NotifyOnExpiry,
                    NotifyOnUnusualActivity = ak.NotifyOnUnusualActivity,
                    CreatedAt = DateTime.UtcNow.AddDays(-20),
                };
                await context.ApiKeys.AddAsync(apiKey, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var ahlyApiKey = await context
            .ApiKeys.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x =>
                    x.TenantId == DevSeedConstants.AhlyTenantId
                    && x.Name == "Ahly Mobile App Partner Key",
                ct
            );
        var falconApiKey = await context
            .ApiKeys.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x =>
                    x.TenantId == DevSeedConstants.FalconTenantId
                    && x.Name == "Falcon Padel Live Scoreboard Key",
                ct
            );

        // ── 3. Daily Stats for Ahly & Falcon Keys ──
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        if (ahlyApiKey != null && falconApiKey != null)
        {
            var stats = new[]
            {
                new
                {
                    ApiKeyId = ahlyApiKey.Id,
                    TenantId = ahlyApiKey.TenantId,
                    Date = yesterday,
                    TotalHits = 450L,
                    SuccessHits = 445L,
                    FailureHits = 5L,
                    AvgResponseTimeMs = 38.5,
                    PeakHitsInHour = 62L,
                },
                new
                {
                    ApiKeyId = falconApiKey.Id,
                    TenantId = falconApiKey.TenantId,
                    Date = yesterday,
                    TotalHits = 920L,
                    SuccessHits = 918L,
                    FailureHits = 2L,
                    AvgResponseTimeMs = 24.2,
                    PeakHitsInHour = 110L,
                },
            };

            foreach (var st in stats)
            {
                var existing = await context
                    .ApiKeyDailyStats.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(x => x.ApiKeyId == st.ApiKeyId && x.Date == st.Date, ct);
                if (existing == null)
                {
                    var dailyStat = new ApiKeyDailyStats
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = st.ApiKeyId,
                        TenantId = st.TenantId,
                        Date = st.Date,
                        TotalHits = st.TotalHits,
                        SuccessHits = st.SuccessHits,
                        FailureHits = st.FailureHits,
                        AvgResponseTimeMs = st.AvgResponseTimeMs,
                        PeakHitsInHour = st.PeakHitsInHour,
                    };
                    await context.ApiKeyDailyStats.AddAsync(dailyStat, ct);
                    await context.SaveChangesAsync(ct);
                }
            }
        }

        // ── 4. Webhook Subscription ──
        var existingWebhook = await context
            .WebhookSubscriptions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x =>
                    x.TenantId == DevSeedConstants.AhlyTenantId
                    && x.Url == "https://api.ahlyclub.com/webhooks/scripe",
                ct
            );
        if (existingWebhook == null)
        {
            var rawDevWebhookSecret = Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData("ahly-dev-webhook-seed-v1"u8)
            );
            var secretProtector =
                scope.ServiceProvider.GetService<Core.Application.Abstractions.IWebhookSecretProtector>();
            var persistedDevSecret =
                secretProtector is not null
                    ? secretProtector.Protect(rawDevWebhookSecret, DevSeedConstants.AhlyTenantId)
                    : rawDevWebhookSecret;

            existingWebhook = new Core.Domain.Entities.WebhookSubscription
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                Scope = Core.Domain.Enums.WebhookScope.TenantOnly,
                Url = "https://api.ahlyclub.com/webhooks/scripe",
                Description = "Ahly internal club ERP webhook dispatch endpoint",
                Events = ["facility.booking.created", "finance.invoice.paid"],
                Secret = persistedDevSecret,
                MaxRetries = 3,
                MaxConsecutiveFailures = 10,
                TotalDeliveries = 142L,
                SuccessfulDeliveries = 140L,
                FailedDeliveries = 2L,
                LastDeliveryAt = DateTime.UtcNow.AddHours(-2),
                LastDeliveryStatus = "200 OK",
                CreatedAt = DateTime.UtcNow.AddDays(-10),
            };
            await context.WebhookSubscriptions.AddAsync(existingWebhook, ct);
            await context.SaveChangesAsync(ct);
        }

        // ── 5. Webhook Delivery Logs ──
        var existingDelivery = await context
            .WebhookDeliveryLogs.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.SubscriptionId == existingWebhook.Id, ct);
        if (existingDelivery == null)
        {
            var deliveryLog = new Core.Domain.Entities.WebhookDeliveryLog
            {
                Id = Guid.NewGuid(),
                SubscriptionId = existingWebhook.Id,
                TenantId = existingWebhook.TenantId,
                EventDeliveryId = Guid.NewGuid(),
                EventTenantId = DevSeedConstants.AhlyTenantId,
                EventType = "facility.booking.created",
                PayloadJson =
                    $"{{\"reservationNumber\":\"RES-AHLY-1002\",\"facilityId\":\"{DevSeedConstants.AhlyMainFacilityId}\",\"timestamp\":\"2026-10-15T18:00:00Z\"}}",
                RequestUrl = "https://api.ahlyclub.com/webhooks/scripe",
                RequestHeaders =
                    "{\"Content-Type\":\"application/json\",\"User-Agent\":\"SCRIPE-Webhook/1.0\"}",
                HttpStatusCode = 200,
                ResponseBody = "{\"status\":\"received\",\"ackId\":\"ahly-ack-9912\"}",
                ErrorMessage = null,
                Status = Core.Domain.Enums.DeliveryStatus.Delivered,
                MaxAttempts = 3,
                AttemptNumber = 1,
                LatencyMs = 45.2,
                IsSuccess = true,
                CreatedAt = DateTime.UtcNow.AddHours(-18),
            };
            await context.WebhookDeliveryLogs.AddAsync(deliveryLog, ct);
            await context.SaveChangesAsync(ct);
        }

        // ── 6. API Key Usage Logs ──
        if (ahlyApiKey != null && falconApiKey != null)
        {
            var usageLogs = new[]
            {
                new
                {
                    ApiKeyId = ahlyApiKey.Id,
                    TenantId = ahlyApiKey.TenantId,
                    Endpoint = "/api/v1/facilities",
                    Method = "GET",
                    StatusCode = 200,
                    ResponseTimeMs = 32,
                    IpAddress = "197.38.45.12",
                    RequestedAt = DateTime.UtcNow.AddMinutes(-25),
                },
                new
                {
                    ApiKeyId = ahlyApiKey.Id,
                    TenantId = ahlyApiKey.TenantId,
                    Endpoint = "/api/v1/bookings/availability",
                    Method = "GET",
                    StatusCode = 200,
                    ResponseTimeMs = 48,
                    IpAddress = "197.38.45.12",
                    RequestedAt = DateTime.UtcNow.AddMinutes(-15),
                },
                new
                {
                    ApiKeyId = falconApiKey.Id,
                    TenantId = falconApiKey.TenantId,
                    Endpoint = "/api/v1/courts/status",
                    Method = "GET",
                    StatusCode = 200,
                    ResponseTimeMs = 21,
                    IpAddress = "185.12.98.24",
                    RequestedAt = DateTime.UtcNow.AddMinutes(-10),
                },
            };

            foreach (var ul in usageLogs)
            {
                var existing = await context
                    .ApiKeyUsageLogs.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.ApiKeyId == ul.ApiKeyId
                            && x.Endpoint == ul.Endpoint
                            && x.RequestedAt == ul.RequestedAt,
                        ct
                    );
                if (existing == null)
                {
                    var usageLog = new ApiKeyUsageLog
                    {
                        Id = Guid.NewGuid(),
                        ApiKeyId = ul.ApiKeyId,
                        TenantId = ul.TenantId,
                        Endpoint = ul.Endpoint,
                        Method = ul.Method,
                        StatusCode = ul.StatusCode,
                        ResponseTimeMs = ul.ResponseTimeMs,
                        IpAddress = ul.IpAddress,
                        RequestedAt = ul.RequestedAt,
                    };
                    await context.ApiKeyUsageLogs.AddAsync(usageLog, ct);
                    await context.SaveChangesAsync(ct);
                }
            }

            // ── 7. API Key Scope Change Logs ──
            var existingScopeLog = await context
                .ApiKeyScopeChangeLogs.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.ApiKeyId == ahlyApiKey.Id, ct);
            if (existingScopeLog == null)
            {
                var changeLog = new ApiKeyScopeChangeLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = ahlyApiKey.Id,
                    TenantId = ahlyApiKey.TenantId,
                    PreviousScopes = "venue.read,facility.read",
                    NewScopes = "venue.read,facility.read,booking.create",
                    ChangedAt = DateTime.UtcNow.AddDays(-10),
                    ChangedByUserId = DevSeedConstants.AhlySuperUserId.ToString(),
                    ChangedByUserName = "ahly.admin@ahlyclub.eg",
                };
                await context.ApiKeyScopeChangeLogs.AddAsync(changeLog, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Integrations dev data seeding complete ✅");
    }
}
