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
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IntegrationsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();

        // ── 1. Integrations ──
        var integrations = new[]
        {
            new
            {
                Id = Guid.Parse("00000000-0000-intg-0000-000000000001"),
                Name = "Scripe Partner Ecosystem Bridge",
                Description = "Machine-to-machine API gateway connecting partner mobile apps and IoT scoreboards"
            },
            new
            {
                Id = Guid.Parse("00000000-0000-intg-0000-000000000002"),
                Name = "External Webhook Notification Dispatcher",
                Description = "High-throughput HMAC-SHA256 signed event webhook bridge"
            }
        };

        foreach (var ig in integrations)
        {
            var existing = await context.Integrations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == ig.Id, ct);
            if (existing == null)
            {
                var integration = new Integration
                {
                    Id = ig.Id,
                    Name = ig.Name,
                    Description = ig.Description,
                    CreatedAt = DateTime.UtcNow.AddDays(-15)
                };
                await context.Integrations.AddAsync(integration, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 2. Api Keys ──
        var ahlyApiKeyId = Guid.Parse("11111111-0000-intg-0000-000000000001");
        var falconApiKeyId = Guid.Parse("33333333-0000-intg-0000-000000000001");
        var apexApiKeyId = Guid.Parse("44444444-0000-intg-0000-000000000001");

        var apiKeys = new[]
        {
            new
            {
                Id = ahlyApiKeyId,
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
                LastUsedFromIp = "197.38.45.12"
            },
            new
            {
                Id = falconApiKeyId,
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
                LastUsedFromIp = "185.12.98.24"
            },
            new
            {
                Id = apexApiKeyId,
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
                LastUsedFromIp = "41.233.102.5"
            }
        };

        foreach (var ak in apiKeys)
        {
            var existing = await context.ApiKeys.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == ak.Id, ct);
            if (existing == null)
            {
                var apiKey = new ApiKey
                {
                    Id = ak.Id,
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
                    CreatedAt = DateTime.UtcNow.AddDays(-20)
                };
                await context.ApiKeys.AddAsync(apiKey, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 3. Daily Stats for Ahly & Falcon Keys ──
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var stats = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0002-intg-0000-000000000001"),
                ApiKeyId = ahlyApiKeyId,
                Date = yesterday,
                TotalHits = 450L,
                SuccessHits = 445L,
                FailureHits = 5L,
                AvgResponseTimeMs = 38.5,
                PeakHitsInHour = 62L
            },
            new
            {
                Id = Guid.Parse("33333333-0002-intg-0000-000000000001"),
                ApiKeyId = falconApiKeyId,
                Date = yesterday,
                TotalHits = 920L,
                SuccessHits = 918L,
                FailureHits = 2L,
                AvgResponseTimeMs = 24.2,
                PeakHitsInHour = 110L
            }
        };

        foreach (var st in stats)
        {
            var existing = await context.ApiKeyDailyStats.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == st.Id, ct);
            if (existing == null)
            {
                var dailyStat = new ApiKeyDailyStats
                {
                    Id = st.Id,
                    ApiKeyId = st.ApiKeyId,
                    Date = st.Date,
                    TotalHits = st.TotalHits,
                    SuccessHits = st.SuccessHits,
                    FailureHits = st.FailureHits,
                    AvgResponseTimeMs = st.AvgResponseTimeMs,
                    PeakHitsInHour = st.PeakHitsInHour
                };
                await context.ApiKeyDailyStats.AddAsync(dailyStat, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 4. Webhook Subscription ──
        var webhookId = Guid.Parse("11111111-0001-intg-0000-000000000001");
        var existingWebhook = await context.WebhookSubscriptions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == webhookId, ct);
        if (existingWebhook == null)
        {
            var webhook = new Core.Domain.Entities.WebhookSubscription
            {
                Id = webhookId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Scope = Core.Domain.Enums.WebhookScope.TenantOnly,
                Url = "https://api.ahlyclub.com/webhooks/scripe",
                Description = "Ahly internal club ERP webhook dispatch endpoint",
                Events = ["facility.booking.created", "finance.invoice.paid"],
                Secret = "whsec_ahly_dev_secret_key_8f12a34b5c6d7e8f9a0b1c2d3e4f5a6b",
                MaxRetries = 3,
                MaxConsecutiveFailures = 10,
                TotalDeliveries = 142L,
                SuccessfulDeliveries = 140L,
                FailedDeliveries = 2L,
                LastDeliveryAt = DateTime.UtcNow.AddHours(-2),
                LastDeliveryStatus = "200 OK",
                CreatedAt = DateTime.UtcNow.AddDays(-10)
            };
            await context.WebhookSubscriptions.AddAsync(webhook, ct);
            await context.SaveChangesAsync(ct);
        }

        // ── 5. Webhook Delivery Logs ──
        var deliveryLogId = Guid.Parse("11111111-0002-intg-0000-000000000001");
        var existingDelivery = await context.WebhookDeliveryLogs.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == deliveryLogId, ct);
        if (existingDelivery == null)
        {
            var deliveryLog = new Core.Domain.Entities.WebhookDeliveryLog
            {
                Id = deliveryLogId,
                SubscriptionId = webhookId,
                EventDeliveryId = Guid.NewGuid(),
                EventTenantId = DevSeedConstants.AhlyTenantId,
                EventType = "facility.booking.created",
                PayloadJson = "{\"reservationNumber\":\"RES-AHLY-1002\",\"facilityId\":\"11111111-0000-venu-0000-000000000001\",\"timestamp\":\"2026-10-15T18:00:00Z\"}",
                RequestUrl = "https://api.ahlyclub.com/webhooks/scripe",
                RequestHeaders = "{\"Content-Type\":\"application/json\",\"User-Agent\":\"SCRIPE-Webhook/1.0\"}",
                HttpStatusCode = 200,
                ResponseBody = "{\"status\":\"received\",\"ackId\":\"ahly-ack-9912\"}",
                ErrorMessage = null,
                Status = Core.Domain.Enums.DeliveryStatus.Delivered,
                MaxAttempts = 3,
                AttemptNumber = 1,
                LatencyMs = 45.2,
                IsSuccess = true,
                CreatedAt = DateTime.UtcNow.AddHours(-18)
            };
            await context.WebhookDeliveryLogs.AddAsync(deliveryLog, ct);
            await context.SaveChangesAsync(ct);
        }

        // ── 6. API Key Usage Logs ──
        var usageLogs = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0003-intg-0000-000000000001"),
                ApiKeyId = ahlyApiKeyId,
                Endpoint = "/api/v1/facilities",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 32,
                IpAddress = "197.38.45.12",
                RequestedAt = DateTime.UtcNow.AddMinutes(-25)
            },
            new
            {
                Id = Guid.Parse("11111111-0003-intg-0000-000000000002"),
                ApiKeyId = ahlyApiKeyId,
                Endpoint = "/api/v1/bookings/availability",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 48,
                IpAddress = "197.38.45.12",
                RequestedAt = DateTime.UtcNow.AddMinutes(-15)
            },
            new
            {
                Id = Guid.Parse("33333333-0003-intg-0000-000000000001"),
                ApiKeyId = falconApiKeyId,
                Endpoint = "/api/v1/courts/status",
                Method = "GET",
                StatusCode = 200,
                ResponseTimeMs = 21,
                IpAddress = "185.12.98.24",
                RequestedAt = DateTime.UtcNow.AddMinutes(-10)
            }
        };

        foreach (var ul in usageLogs)
        {
            var existing = await context.ApiKeyUsageLogs.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == ul.Id, ct);
            if (existing == null)
            {
                var usageLog = new ApiKeyUsageLog
                {
                    Id = ul.Id,
                    ApiKeyId = ul.ApiKeyId,
                    Endpoint = ul.Endpoint,
                    Method = ul.Method,
                    StatusCode = ul.StatusCode,
                    ResponseTimeMs = ul.ResponseTimeMs,
                    IpAddress = ul.IpAddress,
                    RequestedAt = ul.RequestedAt
                };
                await context.ApiKeyUsageLogs.AddAsync(usageLog, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 7. API Key Scope Change Logs ──
        var scopeChangeId = Guid.Parse("11111111-0004-intg-0000-000000000001");
        var existingScopeLog = await context.ApiKeyScopeChangeLogs.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == scopeChangeId, ct);
        if (existingScopeLog == null)
        {
            var changeLog = new ApiKeyScopeChangeLog
            {
                Id = scopeChangeId,
                ApiKeyId = ahlyApiKeyId,
                PreviousScopes = "venue.read,facility.read",
                NewScopes = "venue.read,facility.read,booking.create",
                ChangedAt = DateTime.UtcNow.AddDays(-10),
                ChangedByUserId = DevSeedConstants.AhlySuperAdminId.ToString(),
                ChangedByUserName = "ahly.admin@ahlyclub.eg"
            };
            await context.ApiKeyScopeChangeLogs.AddAsync(changeLog, ct);
            await context.SaveChangesAsync(ct);
        }

        logger.LogInformation("Integrations dev data seeding complete ✅");
    }
}
