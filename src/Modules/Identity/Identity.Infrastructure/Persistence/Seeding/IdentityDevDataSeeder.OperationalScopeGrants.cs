using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent development seeding of <see cref="OperationalScopeGrant"/> records so seeded
/// platform administrators can switch into and drill down across development tenants during UAT
/// without weakening D4 zero-standing-privilege enforcement.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedOperationalScopeGrantsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var superAdmin = await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    !a.IsDeleted
                    && !a.TenantId.HasValue
                    && (
                        a.Username == "superadmin"
                        || a.Email == "admin-seif@scripe.org"
                        || a.Email == "superadmin@scripe-dev.local"
                        || (a.IsSuperAdmin && a.IsProtected)
                    ),
                ct
            );

        var opsAdmin = await context
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                a =>
                    !a.IsDeleted
                    && !a.TenantId.HasValue
                    && (
                        a.Id == DevSeedConstants.PlatformOpsAdminId
                        || a.Username == "opsadmin"
                        || a.Email == "opsadmin@scripe-dev.local"
                    ),
                ct
            );

        var platformGrantees = new[] { superAdmin, opsAdmin }
            .Where(a => a is not null)
            .Select(a => a!.Id)
            .Distinct()
            .ToList();

        if (platformGrantees.Count == 0)
            return;

        var now = DateTime.UtcNow;
        var targetExpiresAt = now.AddYears(1);
        var refreshThreshold = now.AddDays(30);
        var seededCount = 0;

        foreach (var tc in GetTenantContentConfigs())
        {
            var tenantExists = await context
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(
                    t => t.Id == tc.TenantId && !t.IsDeleted && t.IsActive && !t.IsSuspended,
                    ct
                );
            if (!tenantExists)
                continue;

            var grantingAdminId = await context
                .Admins.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a =>
                    !a.IsDeleted
                    && a.TenantId == tc.TenantId
                    && (
                        a.Id == tc.SuperAdminId
                        || a.Username == $"{tc.Code.ToLower()}admin"
                        || a.Email == tc.AdminEmail
                    )
                )
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(ct);

            if (!grantingAdminId.HasValue)
                continue;

            foreach (var granteeId in platformGrantees)
            {
                if (granteeId == grantingAdminId.Value)
                    continue;

                var existingGrant = await context
                    .OperationalScopeGrants.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        g =>
                            g.AdminId == granteeId
                            && g.TenantId == tc.TenantId
                            && g.TargetKind == OperationalScopeTargetKind.TenantContext
                            && g.TargetId == tc.TenantId
                            && !g.IsDeleted
                            && !g.IsRevoked,
                        ct
                    );

                if (existingGrant is null)
                {
                    await context.OperationalScopeGrants.AddAsync(
                        new OperationalScopeGrant
                        {
                            Id = Guid.NewGuid(),
                            AdminId = granteeId,
                            TenantId = tc.TenantId,
                            TargetKind = OperationalScopeTargetKind.TenantContext,
                            TargetId = tc.TenantId,
                            GrantedAt = now.AddMinutes(-5),
                            ExpiresAt = targetExpiresAt,
                            Reason = $"Development UAT tenant-context grant ({tc.Code})",
                            GrantedByAdminId = grantingAdminId.Value,
                            IsRevoked = false,
                            CreatedAt = now,
                            CreatedBy = grantingAdminId.Value,
                        },
                        ct
                    );
                    seededCount++;
                }
                else if (
                    !existingGrant.ExpiresAt.HasValue
                    || existingGrant.ExpiresAt.Value <= refreshThreshold
                )
                {
                    if (existingGrant.GrantedAt > now)
                        existingGrant.GrantedAt = now.AddMinutes(-5);
                    existingGrant.ExpiresAt = targetExpiresAt;
                    seededCount++;
                }
            }
        }

        if (seededCount > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded or refreshed {Count} development OperationalScopeGrant(s) for platform admins.",
                seededCount
            );
        }

        // Branch-scoped HRMS Manager (Gezira Main Campus only, proving multi-branch isolation)
        var ahlyGrantAdmin = await context
            .Admins.IgnoreQueryFilters()
            .Where(a =>
                a.TenantId == DevSeedConstants.AhlyTenantId && a.IsProtected && !a.IsDeleted
            )
            .OrderBy(a => a.CreatedAt)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(ct);

        if (ahlyGrantAdmin.HasValue)
        {
            var existingBranchGrant = await context
                .OperationalScopeGrants.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    g =>
                        g.AdminId == DevSeedConstants.AhlyBranchMgrAdminId
                        && g.TenantId == DevSeedConstants.AhlyTenantId
                        && g.TargetKind == OperationalScopeTargetKind.Branch
                        && g.TargetId == DevSeedConstants.AhlyMainBranchId
                        && !g.IsDeleted
                        && !g.IsRevoked,
                    ct
                );

            if (existingBranchGrant is null)
            {
                await context.OperationalScopeGrants.AddAsync(
                    new OperationalScopeGrant
                    {
                        Id = Guid.NewGuid(),
                        AdminId = DevSeedConstants.AhlyBranchMgrAdminId,
                        TenantId = DevSeedConstants.AhlyTenantId,
                        TargetKind = OperationalScopeTargetKind.Branch,
                        TargetId = DevSeedConstants.AhlyMainBranchId,
                        GrantedAt = now.AddMinutes(-5),
                        ExpiresAt = targetExpiresAt,
                        Reason = "Development UAT Gezira main branch HRMS scope grant",
                        GrantedByAdminId = ahlyGrantAdmin.Value,
                        IsRevoked = false,
                        CreatedAt = now,
                        CreatedBy = ahlyGrantAdmin.Value,
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
            else if (
                !existingBranchGrant.ExpiresAt.HasValue
                || existingBranchGrant.ExpiresAt.Value <= refreshThreshold
            )
            {
                existingBranchGrant.ExpiresAt = targetExpiresAt;
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
