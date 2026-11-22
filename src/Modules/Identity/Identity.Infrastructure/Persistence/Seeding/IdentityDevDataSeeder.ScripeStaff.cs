using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Internal SCRIPE staff roles, RBAC/ABAC permission assignments, and development admin
/// provisioning for commercial revenue and demo arena operations.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record ScripeInternalStaffSpec(
        Guid AdminId,
        Guid RoleId,
        string RoleCode,
        string RoleNameEn,
        string RoleNameAr,
        string RoleDescEn,
        string RoleDescAr,
        string Username,
        string Email,
        string FirstName,
        string LastName,
        string PhoneNumber,
        string StaffCode,
        Func<Permission, bool> PermissionSelector,
        bool ApplySalesRepFieldRestrictions = false
    );

    private static async Task<List<Guid>> SeedScripeInternalStaffAsync(
        IdentityDbContext context,
        Guid scripeTenantId,
        string hashedPassword,
        List<Permission> tenantEligiblePerms,
        DateTime utcNow,
        ILogger logger,
        CancellationToken ct
    )
    {
        var specs = GetScripeStaffSpecs(scripeTenantId);
        var adminIds = new List<Guid>(specs.Count);

        foreach (var spec in specs)
        {
            var role = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    r =>
                        r.Id == spec.RoleId
                        || (r.TenantId == scripeTenantId && r.Code == spec.RoleCode),
                    ct
                );

            if (role is null)
            {
                role = new Role
                {
                    Id = spec.RoleId,
                    NameEn = spec.RoleNameEn,
                    NameAr = spec.RoleNameAr,
                    Code = spec.RoleCode,
                    DescriptionEn = spec.RoleDescEn,
                    DescriptionAr = spec.RoleDescAr,
                    TenantId = scripeTenantId,
                    IsSystem = false,
                    IsTenantSuperAdmin = false,
                    IsDeletable = true,
                    IsActive = true,
                    Priority = 120,
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.Roles.AddAsync(role, ct);
                await context.SaveChangesAsync(ct);
            }

            var eligible = tenantEligiblePerms.Where(spec.PermissionSelector).ToList();
            var existingRolePermIds = (
                await context
                    .RolePermissions.IgnoreQueryFilters()
                    .Where(rp => rp.RoleId == role.Id && !rp.IsDeleted)
                    .Select(rp => rp.PermissionId)
                    .ToListAsync(ct)
            ).ToHashSet();

            var missingPerms = eligible
                .Where(p => !existingRolePermIds.Contains(p.Id))
                .Select(p => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = p.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson =
                        spec.ApplySalesRepFieldRestrictions
                        && p.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                            : "[]",
                    IsActive = true,
                    CreatedAt = utcNow.AddMonths(-6),
                })
                .ToList();

            if (missingPerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            var admin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.TenantId == scripeTenantId
                        && (
                            a.Id == spec.AdminId
                            || a.Username == spec.Username
                            || a.Email == spec.Email
                        ),
                    ct
                );

            if (admin is null)
            {
                admin = new Admin
                {
                    Id = spec.AdminId,
                    Username = spec.Username,
                    Email = spec.Email,
                    FirstName = spec.FirstName,
                    LastName = spec.LastName,
                    PhoneNumber = spec.PhoneNumber,
                    PasswordHash = hashedPassword,
                    MustChangePassword = false,
                    TenantId = scripeTenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    StaffCode = spec.StaffCode,
                    ClubAffiliation = "SCRIPE Internal HQ",
                    ActiveBranchName = "Cairo HQ & Showcase Hub",
                    CreatedAt = utcNow.AddMonths(-6),
                };
                await context.Admins.AddAsync(admin, ct);
                logger.LogInformation(
                    "Seeded SCRIPE internal staff account: {Username} ({RoleCode})",
                    spec.Username,
                    spec.RoleCode
                );
            }
            else
            {
                admin.PasswordHash = hashedPassword;
                admin.MustChangePassword = false;
                admin.IsActive = true;
                admin.IsDeleted = false;
                admin.DeletedAt = null;
                admin.IsAccountActivated = true;
                admin.IsProtected = false;
                admin.FailedLoginAttempts = 0;
                admin.LockoutEnd = null;
            }

            await context.SaveChangesAsync(ct);
            adminIds.Add(admin.Id);

            var hasRoleLink = await context
                .AdminRoles.IgnoreQueryFilters()
                .AnyAsync(
                    ar => ar.AdminId == admin.Id && ar.RoleId == role.Id && !ar.IsDeleted,
                    ct
                );

            if (!hasRoleLink)
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = admin.Id,
                        RoleId = role.Id,
                        TenantId = scripeTenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = utcNow.AddMonths(-6),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }

        return adminIds;
    }
}
