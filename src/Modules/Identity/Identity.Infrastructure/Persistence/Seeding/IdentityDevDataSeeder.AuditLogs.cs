using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development audit log timeline seeding for sovereign platform and tenant operations.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedAuditLogsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.AuditLogs.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var platformSuperUserId = await ResolvePlatformSuperUserIdAsync(context, ct);

        var sampleLogs = new List<AuditLog>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EventType = AuditEventTypes.Login,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/login",
                EntityType = "User",
                UserId = platformSuperUserId == Guid.Empty ? null : platformSuperUserId,
                Username = "superadmin",
                IsOperationalUser = true,
                IpAddress = "192.168.1.100",
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SCRIPE-Web/2.4",
                StatusCode = 200,
                DurationMs = 38,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddHours(-2),
                ModuleTag = "Identity",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Login,
                HttpMethod = "POST",
                Endpoint = "/api/v1/auth/login",
                EntityType = "User",
                UserId = DevSeedConstants.AhlySuperUserId,
                Username = "ahly.user",
                IsOperationalUser = true,
                IpAddress = "197.38.12.4",
                UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) SCRIPE-Web/2.4",
                StatusCode = 200,
                DurationMs = 45,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddHours(-4),
                ModuleTag = "Identity",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/venues/facilities",
                EntityType = "Facility",
                EntityId = DevSeedConstants.AhlyMainFacilityId.ToString(),
                UserId = DevSeedConstants.AhlySuperUserId,
                Username = "ahly.user",
                IsOperationalUser = true,
                IpAddress = "197.38.12.4",
                StatusCode = 201,
                DurationMs = 112,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-5),
                ModuleTag = "Venue",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Update,
                HttpMethod = "PUT",
                Endpoint = "/api/v1/person-profiles/" + DevSeedConstants.AthleteOmarContactId,
                EntityType = "Person",
                EntityId = DevSeedConstants.AthleteOmarContactId.ToString(),
                UserId = DevSeedConstants.AhlySuperUserId,
                Username = "ahly.user",
                IsOperationalUser = true,
                IpAddress = "197.38.12.4",
                StatusCode = 200,
                DurationMs = 64,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-3),
                ModuleTag = "Contacts",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/entitlements/customer-account-subscriptions",
                EntityType = "CustomerAccountSubscription",
                UserId = DevSeedConstants.AhlySuperUserId,
                Username = "ahly.user",
                IsOperationalUser = true,
                IpAddress = "197.38.12.4",
                StatusCode = 201,
                DurationMs = 89,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-2),
                ModuleTag = "Entitlements",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                EventType = AuditEventTypes.Create,
                HttpMethod = "POST",
                Endpoint = "/api/v1/venues/reservations",
                EntityType = "Reservation",
                UserId = DevSeedConstants.FalconSuperUserId,
                Username = "falcon.user",
                IsOperationalUser = true,
                IpAddress = "86.98.112.50",
                StatusCode = 201,
                DurationMs = 95,
                IsSuccess = true,
                Timestamp = DateTime.UtcNow.AddDays(-1),
                ModuleTag = "Venue",
            },
        };

        await context.AuditLogs.AddRangeAsync(sampleLogs, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} system audit log records", sampleLogs.Count);
    }
}
