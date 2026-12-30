using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Tenant permission pools, custom role assignments, and tenant-specific development content seeding.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record TenantContentConfig
    {
        public required Guid TenantId { get; init; }
        public required string Code { get; init; }
        public required Guid SuperUserId { get; init; }
        public required Guid PendingUserId { get; init; }
        public required string UserEmail { get; init; }
        public required string PendingEmail { get; init; }
        public required string UserFirst { get; init; }
        public required string UserLast { get; init; }
        public required string PendingFirst { get; init; }
        public required string PendingLast { get; init; }
    }

    private static IReadOnlyList<TenantContentConfig> GetTenantContentConfigs() =>
        [
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                SuperUserId = DevSeedConstants.AhlySuperUserId,
                PendingUserId = DevSeedConstants.AhlyPendingUserId,
                UserEmail = "ahly.admin@scripe-dev.local",
                PendingEmail = "ahly.assistant@scripe-dev.local",
                UserFirst = "Ahmed",
                UserLast = "El-Shenawy",
                PendingFirst = "Hossam",
                PendingLast = "Ashour",
            },
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.CityTenantId,
                Code = "CITY",
                SuperUserId = DevSeedConstants.CitySuperUserId,
                PendingUserId = DevSeedConstants.CityPendingUserId,
                UserEmail = "city.admin@scripe-dev.local",
                PendingEmail = "city.assistant@scripe-dev.local",
                UserFirst = "Oliver",
                UserLast = "Sterling",
                PendingFirst = "Marcus",
                PendingLast = "Vance",
            },
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Code = "FALCON",
                SuperUserId = DevSeedConstants.FalconSuperUserId,
                PendingUserId = DevSeedConstants.FalconPendingUserId,
                UserEmail = "falcon.admin@scripe-dev.local",
                PendingEmail = "falcon.assistant@scripe-dev.local",
                UserFirst = "Rashid",
                UserLast = "Al-Maktoum",
                PendingFirst = "Zayed",
                PendingLast = "Mansoor",
            },
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Code = "APEX",
                SuperUserId = DevSeedConstants.ApexSuperUserId,
                PendingUserId = DevSeedConstants.ApexPendingUserId,
                UserEmail = "apex.admin@scripe-dev.local",
                PendingEmail = "apex.assistant@scripe-dev.local",
                UserFirst = "Sarah",
                UserLast = "Connor",
                PendingFirst = "Michael",
                PendingLast = "Phelps",
            },
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Code = "COMMUNITY",
                SuperUserId = DevSeedConstants.CommunitySuperUserId,
                PendingUserId = DevSeedConstants.CommunityPendingUserId,
                UserEmail = "community.admin@scripe-dev.local",
                PendingEmail = "community.assistant@scripe-dev.local",
                UserFirst = "Youssef",
                UserLast = "Nasser",
                PendingFirst = "Mona",
                PendingLast = "Ibrahim",
            },
            new TenantContentConfig
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Code = "ACFC",
                SuperUserId = DevSeedConstants.ArabContractorsSuperUserId,
                PendingUserId = DevSeedConstants.ArabContractorsPendingUserId,
                UserEmail = "acfc.admin@scripe-dev.local",
                PendingEmail = "acfc.assistant@scripe-dev.local",
                UserFirst = "Mohsen",
                UserLast = "Salah",
                PendingFirst = "Sherif",
                PendingLast = "El-Khashab",
            },
        ];

    private static async Task SeedTenantContentAsync(
        IdentityDbContext context,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        var allPermissions = await context.Permissions.AsNoTracking().ToListAsync(ct);
        foreach (var tc in GetTenantContentConfigs())
        {
            var tenantEligiblePerms = await SeedTenantPermissionPoolAsync(
                context,
                tc.TenantId,
                allPermissions,
                ct
            );
            var (superRoleId, venueMgrRoleId) = await SeedTenantCoreRolesAsync(
                context,
                tc,
                tenantEligiblePerms,
                ct
            );
            var actualSuperUserId = await SeedTenantCoreUsersAsync(
                context,
                tc,
                superRoleId,
                venueMgrRoleId,
                hashedPassword,
                logger,
                ct
            );
            await SeedTenantUserGroupsAsync(context, tc, actualSuperUserId, ct);
            await SeedDepartmentalPersonasForTenantAsync(
                context,
                tc.TenantId,
                tc.Code,
                hashedPassword,
                tenantEligiblePerms,
                logger,
                ct
            );
        }
    }

    private static async Task<List<Permission>> SeedTenantPermissionPoolAsync(
        IdentityDbContext context,
        Guid tenantId,
        List<Permission> allPermissions,
        CancellationToken ct
    )
    {
        var tenantEligiblePerms = allPermissions
            .Where(p =>
                !p.PlatformOnly
                && !p.Resource.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
            )
            .ToList();

        var existingTenantPermIds = await context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == tenantId)
            .Select(tp => tp.PermissionId)
            .ToListAsync(ct);
        var existingTenantPermSet = existingTenantPermIds.ToHashSet();

        var assignedBy = await ResolvePlatformSuperUserIdAsync(context, ct);
        var missingTenantPerms = tenantEligiblePerms
            .Where(p => !existingTenantPermSet.Contains(p.Id))
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .Select(p => new TenantPermission
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PermissionId = p.Id,
                AssignedBy = assignedBy,
                AssignedAt = DateTime.UtcNow.AddMonths(-10),
            })
            .ToList();

        if (missingTenantPerms.Count > 0)
        {
            await context.TenantPermissions.AddRangeAsync(missingTenantPerms, ct);
            await context.SaveChangesAsync(ct);
        }
        return tenantEligiblePerms;
    }
}
