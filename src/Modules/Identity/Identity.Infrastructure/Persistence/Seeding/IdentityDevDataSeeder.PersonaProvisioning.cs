using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Departmental persona provisioning helpers creating admin, role, group, and contact records.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task ProvisionDepartmentalPersonasAsync(
        IdentityDbContext context,
        Guid tenantId,
        string tenantCode,
        string hashedPassword,
        List<Permission> tenantEligiblePerms,
        List<DepartmentalPersona> personas,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Seed each persona role, role-permissions, admin, and admin-role
        foreach (var persona in personas)
        {
            var roleCode = $"T_{tenantCode}_{persona.RoleSuffix}";
            var role = await context
                .Roles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    r => r.Id == persona.RoleId || (r.Code == roleCode && r.TenantId == tenantId),
                    ct
                );
            if (role == null)
            {
                role = new Role
                {
                    Id = persona.RoleId,
                    NameEn = $"{persona.RoleNameEn} - {tenantCode}",
                    NameAr = $"{persona.RoleNameAr} - {tenantCode}",
                    Code = roleCode,
                    DescriptionEn = persona.RoleDescEn,
                    DescriptionAr = persona.RoleDescAr,
                    TenantId = tenantId,
                    IsSystem = false,
                    IsDeletable = true,
                    IsActive = true,
                    Priority = 150,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Roles.AddAsync(role, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                role.Code = roleCode;
                role.NameEn = $"{persona.RoleNameEn} - {tenantCode}";
                role.NameAr = $"{persona.RoleNameAr} - {tenantCode}";
                role.DescriptionEn = persona.RoleDescEn;
                role.DescriptionAr = persona.RoleDescAr;
                role.IsActive = true;
                await context.SaveChangesAsync(ct);
            }

            var eligible = tenantEligiblePerms
                .Where(persona.PermissionSelector)
                .GroupBy(x => x.Id)
                .Select(g => g.First())
                .ToList();
            var existingRolePermIds = await context
                .RolePermissions.IgnoreQueryFilters()
                .Where(rp => rp.RoleId == role.Id)
                .Select(rp => rp.PermissionId)
                .ToListAsync(ct);
            var existingPermSet = existingRolePermIds.ToHashSet();
            var isSalesRep = persona.RoleSuffix == "CRM_SALES_REP";

            var missingPerms = eligible
                .Where(x => !existingPermSet.Contains(x.Id))
                .Select(x => new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = x.Id,
                    ScopeOverride = "own_tenant",
                    RestrictedFieldsJson =
                        isSalesRep
                        && x.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                            : "[]",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                })
                .ToList();

            if (missingPerms.Count > 0)
            {
                await context.RolePermissions.AddRangeAsync(missingPerms, ct);
                await context.SaveChangesAsync(ct);
            }

            if (isSalesRep)
            {
                var existingSalesPerms = await context
                    .RolePermissions.IgnoreQueryFilters()
                    .Where(rp => rp.RoleId == role.Id)
                    .ToListAsync(ct);
                var modified = false;
                foreach (var rp in existingSalesPerms)
                {
                    var perm = eligible.FirstOrDefault(p => p.Id == rp.PermissionId);
                    if (
                        perm != null
                        && perm.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        if (
                            rp.RestrictedFieldsJson
                            != "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                        )
                        {
                            rp.RestrictedFieldsJson =
                                "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]";
                            modified = true;
                        }
                    }
                }
                if (modified)
                {
                    await context.SaveChangesAsync(ct);
                }
            }

            var existingAdmin = await context
                .Admins.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == persona.AdminId
                        || a.Username == persona.Username
                        || (a.TenantId == tenantId && a.Email == persona.Email),
                    ct
                );

            Guid adminId;
            if (existingAdmin == null)
            {
                var admin = new Admin
                {
                    Id = persona.AdminId,
                    Username = persona.Username,
                    Email = persona.Email,
                    FirstName = persona.FirstName,
                    LastName = persona.LastName,
                    PhoneNumber = persona.PhoneNumber,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 0,
                    LastLoginAt = DateTime.UtcNow.AddHours(-12),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Admins.AddAsync(admin, ct);
                await context.SaveChangesAsync(ct);
                adminId = admin.Id;
                logger.LogInformation(
                    "Seeded Departmental Persona: {Email} ({RoleName}) with password 'P@ssw0rd'",
                    persona.Email,
                    persona.RoleNameEn
                );
            }
            else
            {
                existingAdmin.PasswordHash = hashedPassword;
                existingAdmin.IsActive = true;
                existingAdmin.IsAccountActivated = true;
                existingAdmin.IsProtected = false;
                existingAdmin.FailedLoginAttempts = 0;
                await context.SaveChangesAsync(ct);
                adminId = existingAdmin.Id;
            }

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.AdminId == adminId && ar.RoleId == role.Id, ct)
            )
            {
                await context.AdminRoles.AddAsync(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId,
                        RoleId = role.Id,
                        TenantId = tenantId,
                        InheritToChildren = false,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
