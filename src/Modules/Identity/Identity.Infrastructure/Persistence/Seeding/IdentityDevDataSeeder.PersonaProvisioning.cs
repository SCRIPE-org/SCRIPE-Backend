using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Departmental persona provisioning helpers creating user, role, group, and contact records.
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
        // Seed each persona role, role-permissions, user, and user-role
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
                    RecordScope = ResolveTemplateRecordScope(persona.RoleSuffix, x),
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

            if (
                isSalesRep
                || persona.RoleSuffix.StartsWith("CRM_", StringComparison.OrdinalIgnoreCase)
            )
            {
                var existingRolePerms = await context
                    .RolePermissions.IgnoreQueryFilters()
                    .Where(rp => rp.RoleId == role.Id)
                    .ToListAsync(ct);
                var modified = false;
                foreach (var rp in existingRolePerms)
                {
                    var perm = eligible.FirstOrDefault(p => p.Id == rp.PermissionId);
                    if (perm == null)
                    {
                        continue;
                    }

                    var targetScope = ResolveTemplateRecordScope(persona.RoleSuffix, perm);
                    if (
                        targetScope != null
                        && !string.Equals(
                            rp.RecordScope,
                            targetScope,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    {
                        rp.RecordScope = targetScope;
                        modified = true;
                    }

                    if (
                        isSalesRep
                        && perm.Resource.Equals(
                            "crm.opportunities",
                            StringComparison.OrdinalIgnoreCase
                        )
                        && rp.RestrictedFieldsJson
                            != "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]"
                    )
                    {
                        rp.RestrictedFieldsJson =
                            "[\"estimatedAmount\",\"closeNotes\",\"approvalEvidenceRef\"]";
                        modified = true;
                    }
                }
                if (modified)
                {
                    await context.SaveChangesAsync(ct);
                }
            }

            var existingUser = await context
                .Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == persona.UserId
                        || a.Username == persona.Username
                        || (a.TenantId == tenantId && a.Email == persona.Email),
                    ct
                );

            Guid userId;
            if (existingUser == null)
            {
                var user = new global::Identity.Domain.Entities.User
                {
                    Id = persona.UserId,
                    Username = persona.Username,
                    Email = persona.Email,
                    FirstName = persona.FirstName,
                    LastName = persona.LastName,
                    PhoneNumber = persona.PhoneNumber,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperUser = false,
                    IsProtected = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    FailedLoginAttempts = 0,
                    LastLoginAt = DateTime.UtcNow.AddHours(-12),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.Users.AddAsync(user, ct);
                await context.SaveChangesAsync(ct);
                userId = user.Id;
                logger.LogInformation(
                    "Seeded Departmental Persona: {Email} ({RoleName}) with password 'P@ssw0rd'",
                    persona.Email,
                    persona.RoleNameEn
                );
            }
            else
            {
                existingUser.PasswordHash = hashedPassword;
                existingUser.IsActive = true;
                existingUser.IsAccountActivated = true;
                existingUser.IsProtected = false;
                existingUser.FailedLoginAttempts = 0;
                await context.SaveChangesAsync(ct);
                userId = existingUser.Id;
            }

            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(ar => ar.UserId == userId && ar.RoleId == role.Id, ct)
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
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

    private static string? ResolveTemplateRecordScope(string roleSuffix, Permission perm)
    {
        var isRead =
            perm.Action.Equals("read", StringComparison.OrdinalIgnoreCase)
            || perm.Action.Equals("view", StringComparison.OrdinalIgnoreCase);

        return roleSuffix switch
        {
            "CRM_MANAGER" or "CRM_OPS_USER" or "CRM_EXEC_VIEWER" => "tenant_all",
            "CRM_SALES_MANAGER" => "managed_teams",
            "CRM_SALES_REP_COLLAB" => isRead ? "tenant_all" : "own",
            "CRM_SALES_REP_TEAM" => isRead ? "team" : "own",
            "CRM_SALES_REP_PRIVATE" or "CRM_SALES_REP" => perm.Resource.Equals(
                "crm.accounts",
                StringComparison.OrdinalIgnoreCase
            ) || perm.Resource.Equals("crm.contacts", StringComparison.OrdinalIgnoreCase)
                ? (isRead ? "team" : "own")
                : "own",
            _ => null,
        };
    }
}
