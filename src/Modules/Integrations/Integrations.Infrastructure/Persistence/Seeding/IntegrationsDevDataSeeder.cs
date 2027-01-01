using System.Security.Cryptography;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Features.Webhooks;
using Core.Domain.Entities;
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

        // Only attach example history to rows added by this invocation. A matching name
        // or URL alone does not prove that an existing record belongs to a fixture.
        var keys = await MissingKeysAsync(
            (tenantId, name) =>
                context
                    .ApiKeys.IgnoreQueryFilters()
                    .AnyAsync(key => key.TenantId == tenantId && key.Name == name, ct)
        );
        foreach (var key in keys)
        {
            context.ApiKeys.Add(key);
            context.AddRange(KeyHistory(key));
        }

        var alreadyExists = await context
            .WebhookSubscriptions.IgnoreQueryFilters()
            .AnyAsync(
                row =>
                    row.TenantId == DevSeedConstants.AhlyTenantId
                    && (row.Url == DemoUrl || row.Url == LegacyDemoUrl),
                ct
            );
        if (MissingWebhook(alreadyExists, scope.ServiceProvider) is { } fixture)
        {
            context.WebhookSubscriptions.Add(fixture.Subscription);
            context.WebhookDeliveryLogs.Add(fixture.Delivery);
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Integrations dev data seeding complete");
    }

    /// <summary>Return only new display fixtures, without changing owner or creator grants.</summary>
    internal static async Task<IReadOnlyList<ApiKey>> MissingKeysAsync(
        Func<Guid, string, Task<bool>> alreadyExists
    )
    {
        // Display only. The existing 64-character placeholders cannot match the runtime
        // Base64 SHA-256 lookup (44 characters). Never issue or assign a credential here.
        ApiKey[] fixtures =
        [
            new()
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow.AddDays(-20),
                TenantId = DevSeedConstants.AhlyTenantId,
                Name = "Ahly Mobile App Partner Key",
                Description =
                    "Used by Ahly external mobile partner for facility schedules and booking feeds",
                Prefix = "scr_live",
                KeyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                Scopes = "facilities.view,reservations.view",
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
                OwnerUserId = DevSeedConstants.AhlySuperUserId,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow.AddDays(-20),
                TenantId = DevSeedConstants.FalconTenantId,
                Name = "Falcon Padel Live Scoreboard Key",
                Description =
                    "Machine-to-machine key for court-side digital scoreboards and court monitors",
                Prefix = "scr_live",
                KeyHash = "ca978112ca1bbdcafac231b39a23dc4da786eff8147c4e72b9807785afee48bb",
                Scopes = "reservations.view",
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
                OwnerUserId = DevSeedConstants.FalconSuperUserId,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = false,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow.AddDays(-20),
                TenantId = DevSeedConstants.ApexTenantId,
                Name = "Legacy Timing System Key (Revoked)",
                Description = "Retired integration key for legacy swimming touchpads",
                Prefix = "scr_test",
                KeyHash = "4e07408562bedb8b60ce05c1decfe3ad16b72230967de01f640b7e4729b49fce",
                Scopes = "facilities.view",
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
                OwnerUserId = DevSeedConstants.ApexSuperUserId,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = false,
            },
            new()
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow.AddDays(-20),
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Name = "ACFC Stadium Turnstile & Academy Partner Key",
                Description =
                    "API key for Arab Contractors FC pitch turnstiles and mobile academy portal",
                Prefix = "scr_live",
                KeyHash = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08",
                Scopes = "facilities.view,reservations.view",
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
                OwnerUserId = DevSeedConstants.ArabContractorsSuperUserId,
                NotifyOnExpiry = true,
                NotifyOnUnusualActivity = true,
            },
        ];
        var missing = new List<ApiKey>();
        foreach (var fixture in fixtures)
        {
            if (!await alreadyExists(fixture.TenantId, fixture.Name))
                missing.Add(fixture);
        }
        return missing;
    }

    internal static IEnumerable<object> KeyHistory(ApiKey key)
    {
        var ahly = key.TenantId == DevSeedConstants.AhlyTenantId;
        if (!ahly && key.TenantId != DevSeedConstants.FalconTenantId)
            yield break;

        var now = DateTime.UtcNow;
        yield return new ApiKeyDailyStats
        {
            Id = Guid.NewGuid(),
            ApiKeyId = key.Id,
            TenantId = key.TenantId,
            Date = DateOnly.FromDateTime(now.AddDays(-1)),
            TotalHits = ahly ? 450 : 920,
            SuccessHits = ahly ? 445 : 918,
            FailureHits = ahly ? 5 : 2,
            AvgResponseTimeMs = ahly ? 38.5 : 24.2,
            PeakHitsInHour = ahly ? 62 : 110,
        };

        yield return new ApiKeyUsageLog
        {
            Id = Guid.NewGuid(),
            ApiKeyId = key.Id,
            TenantId = key.TenantId,
            Endpoint = "/api/v1/reservations",
            Method = "GET",
            StatusCode = 200,
            ResponseTimeMs = ahly ? 48 : 21,
            IpAddress = key.LastUsedFromIp,
            RequestedAt = key.LastUsedAt ?? now,
        };
        if (!ahly)
            yield break;

        yield return new ApiKeyUsageLog
        {
            Id = Guid.NewGuid(),
            ApiKeyId = key.Id,
            TenantId = key.TenantId,
            Endpoint = "/api/v1/facilities",
            Method = "GET",
            StatusCode = 200,
            ResponseTimeMs = 32,
            IpAddress = key.LastUsedFromIp,
            RequestedAt = now.AddMinutes(-25),
        };
        yield return new ApiKeyScopeChangeLog
        {
            Id = Guid.NewGuid(),
            ApiKeyId = key.Id,
            TenantId = key.TenantId,
            PreviousScopes = "facilities.view",
            NewScopes = key.Scopes,
            ChangedAt = now.AddDays(-10),
            ChangedByUserId = DevSeedConstants.AhlySuperUserId.ToString(),
            ChangedByUserName = "ahly.admin@ahlyclub.eg",
        };
    }

    private const string LegacyDemoUrl = "https://api.ahlyclub.com/webhooks/scripe";
    private const string DemoUrl = "https://erp.example.invalid/webhooks/scripe";

    internal static (WebhookSubscription Subscription, WebhookDeliveryLog Delivery)? MissingWebhook(
        bool alreadyExists,
        IServiceProvider services
    )
    {
        if (alreadyExists)
            return null;

        const string deliveredEvent = "invoice.paid";
        var tenantId = DevSeedConstants.AhlyTenantId;
        var now = DateTime.UtcNow;
        var deliveredAt = now.AddHours(-2);
        var deliveryId = Guid.NewGuid();
        var protector = services.GetRequiredService<IWebhookSecretProtector>();
        var subscription = new WebhookSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Scope = Core.Domain.Enums.WebhookScope.TenantOnly,
            Url = DemoUrl,
            Description = "Ahly ERP invoice notification example",
            Events = ["invoice.created", deliveredEvent],
            Environment = Core.Domain.Enums.WebhookEnvironment.Development,
            IsActive = false,
            Secret = protector.Protect(
                WebhookSubscriptionPolicy.SigningSecretPrefix
                    + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                tenantId
            ),
            MaxRetries = 3,
            MaxConsecutiveFailures = 10,
            TotalDeliveries = 142L,
            SuccessfulDeliveries = 140L,
            FailedDeliveries = 2L,
            LastDeliveryAt = deliveredAt,
            LastDeliveryStatus = "200 OK",
            CreatedAt = now.AddDays(-10),
        };
        var delivery = new WebhookDeliveryLog
        {
            Id = Guid.NewGuid(),
            SubscriptionId = subscription.Id,
            TenantId = tenantId,
            EventDeliveryId = deliveryId,
            EventTenantId = tenantId,
            EventType = deliveredEvent,
            PayloadJson = JsonSerializer.Serialize(
                new
                {
                    @event = deliveredEvent,
                    deliveryId,
                    tenantId,
                    timestamp = deliveredAt,
                    data = new
                    {
                        invoiceId = Guid.NewGuid(),
                        currency = "USD",
                        amountCents = 4900,
                        status = "paid",
                    },
                }
            ),
            RequestUrl = subscription.Url,
            RequestHeaders =
                "{\"Content-Type\":\"application/json\",\"User-Agent\":\"SCRIPE-Webhook/1.0\"}",
            HttpStatusCode = 200,
            ResponseBody = "{\"status\":\"received\",\"ackId\":\"ahly-ack-9912\"}",
            Status = Core.Domain.Enums.DeliveryStatus.Delivered,
            MaxAttempts = 3,
            AttemptNumber = 1,
            LatencyMs = 45.2,
            IsSuccess = true,
            CreatedAt = deliveredAt,
        };
        return (subscription, delivery);
    }
}
