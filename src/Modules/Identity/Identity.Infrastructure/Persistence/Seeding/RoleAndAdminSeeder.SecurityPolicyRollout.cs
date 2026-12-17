using Core.Domain.ReferenceData;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Commercial tenant security-policy permission rollout and authoritative role matching helpers for <see cref="RoleAndAdminSeeder"/>.
/// </summary>
public static partial class RoleAndAdminSeeder
{
    internal const string SecurityPolicyRolloutEventType = Core.Domain
        .Entities
        .AuditEventTypes
        .SecurityPolicyRollout;

    /// <summary>
    /// Rollout parity for SCRIPE-805 (F-SEC-001): ensures existing commercial tenants whose Edition
    /// pool already includes <c>tenant_settings.update</c> also receive
    /// <c>tenant_security_policy.update</c> in their <see cref="TenantPermission"/> pool without
    /// expanding unrelated Edition permissions or granting policy control to non-admin custom roles.
    /// </summary>
    private static async Task EnsureCommercialSecurityPolicyPoolParityAsync(
        IdentityDbContext context,
        Guid tenantId,
        Guid assignedByRoleId,
        List<Permission> nonPlatformPermissions,
        HashSet<Guid> activeExistingSet,
        HashSet<Guid> existingNonDeletedSet,
        CancellationToken ct
    )
    {
        var tenantSettingsUpdatePerm = nonPlatformPermissions.FirstOrDefault(p =>
            p.Resource.Equals("tenant_settings", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("update", StringComparison.OrdinalIgnoreCase)
        );
        var securityPolicyUpdatePerm = nonPlatformPermissions.FirstOrDefault(p =>
            p.Resource.Equals("tenant_security_policy", StringComparison.OrdinalIgnoreCase)
            && p.Action.Equals("update", StringComparison.OrdinalIgnoreCase)
        );

        if (
            tenantSettingsUpdatePerm is null
            || securityPolicyUpdatePerm is null
            || !activeExistingSet.Contains(tenantSettingsUpdatePerm.Id)
        )
        {
            return;
        }

        var alreadyReconciled = await context
            .AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                a => a.EventType == SecurityPolicyRolloutEventType && a.TenantId == tenantId,
                ct
            );

        if (alreadyReconciled)
        {
            return;
        }

        if (!existingNonDeletedSet.Contains(securityPolicyUpdatePerm.Id))
        {
            await context
                .Set<TenantPermission>()
                .AddAsync(
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PermissionId = securityPolicyUpdatePerm.Id,
                        AssignedBy = assignedByRoleId,
                        AssignedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                        IsDeleted = false,
                    },
                    ct
                );
            activeExistingSet.Add(securityPolicyUpdatePerm.Id);
        }

        await context.AuditLogs.AddAsync(
            new Core.Domain.Entities.AuditLog
            {
                Id = Guid.NewGuid(),
                EventType = SecurityPolicyRolloutEventType,
                EntityType = nameof(TenantPermission),
                EntityId = tenantId.ToString("N"),
                TenantId = tenantId,
                IsSuccess = true,
                ModuleTag = "Identity",
                Timestamp = DateTime.UtcNow,
                Metadata = "Commercial tenant_security_policy.update rollout reconciled.",
            },
            ct
        );
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();
    }

    private static async Task<bool> IsCommercialPoolManagedEmptyAsync(
        IdentityDbContext context,
        Guid tenantId,
        CancellationToken ct
    ) =>
        await context
            .AuditLogs.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                a => a.EventType == SecurityPolicyRolloutEventType && a.TenantId == tenantId,
                ct
            )
        || await context
            .Set<TenantPermission>()
            .IgnoreQueryFilters()
            .AnyAsync(tp => tp.TenantId == tenantId, ct);

    private static bool IsAuthoritativeDefaultRoleTarget(
        Role role,
        HashSet<string> targetRoleCodes,
        HashSet<Guid> internalTenantIds
    ) =>
        targetRoleCodes.Contains(role.Code)
        && (
            role.IsSystem
            || role.IsTenantSuperAdmin
            || (
                role.TenantId.HasValue
                && internalTenantIds.Contains(role.TenantId.Value)
                && !role.CreatedBy.HasValue
                && role.Code.StartsWith("T_SCRIPE_", StringComparison.OrdinalIgnoreCase)
            )
        );
}
