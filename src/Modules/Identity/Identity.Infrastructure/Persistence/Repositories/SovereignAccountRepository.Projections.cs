using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Ecosystem keys, webhooks, and cross-entity projection queries for <see cref="SovereignAccountRepository"/>.
/// </summary>
public sealed partial class SovereignAccountRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminSshKey>> GetSshKeysAsync(Guid adminId, CancellationToken ct = default)
    {
        return await _db.AdminSshKeys
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(k => k.AdminId == adminId && !k.IsDeleted)
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminSshKey> AddSshKeyAsync(AdminSshKey sshKey, CancellationToken ct = default)
    {
        _db.AdminSshKeys.Add(sshKey);
        await _db.SaveChangesAsync(ct);
        return sshKey;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteSshKeyAsync(Guid adminId, Guid sshKeyId, CancellationToken ct = default)
    {
        var item = await _db.AdminSshKeys
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(k => k.Id == sshKeyId && k.AdminId == adminId && !k.IsDeleted, ct);
        if (item is null) return false;
        item.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminWebhook>> GetWebhooksAsync(Guid adminId, CancellationToken ct = default)
    {
        return await _db.AdminWebhooks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(w => w.AdminId == adminId && !w.IsDeleted)
            .OrderByDescending(w => w.CreatedAt)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<AdminWebhook> AddWebhookAsync(AdminWebhook webhook, CancellationToken ct = default)
    {
        _db.AdminWebhooks.Add(webhook);
        await _db.SaveChangesAsync(ct);
        return webhook;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteWebhookAsync(Guid adminId, Guid webhookId, CancellationToken ct = default)
    {
        var item = await _db.AdminWebhooks
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(w => w.Id == webhookId && w.AdminId == adminId && !w.IsDeleted, ct);
        if (item is null) return false;
        item.IsDeleted = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignClubMembershipProjection>> GetClubMembershipsAsync(
        Guid adminId,
        Guid? primaryTenantId,
        string? primaryRoleName,
        CancellationToken ct = default
    )
    {
        var results = new List<SovereignClubMembershipProjection>();

        if (primaryTenantId.HasValue)
        {
            var primaryTenant = await _db.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == primaryTenantId.Value && !t.IsDeleted, ct);

            if (primaryTenant is not null)
            {
                results.Add(new SovereignClubMembershipProjection(
                    primaryTenant.Id.ToString(),
                    primaryTenant.Name,
                    primaryTenant.Address ?? primaryTenant.Code,
                    primaryRoleName ?? "Administrator",
                    primaryTenant.IsActive ? "ACTIVE" : "INACTIVE",
                    true
                ));

                var childBranches = await _db.Tenants
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(t => t.ParentTenantId == primaryTenant.Id && !t.IsDeleted)
                    .OrderBy(t => t.Name)
                    .Take(5)
                    .ToListAsync(ct);

                foreach (var child in childBranches)
                {
                    results.Add(new SovereignClubMembershipProjection(
                        child.Id.ToString(),
                        primaryTenant.Name,
                        child.Name,
                        primaryRoleName ?? "Administrator",
                        child.IsActive ? "ACTIVE" : "INACTIVE",
                        false
                    ));
                }
            }
        }

        var standingMemberships = await (
            from tm in _db.TenantMemberships.IgnoreQueryFilters().AsNoTracking()
            join t in _db.Tenants.IgnoreQueryFilters().AsNoTracking() on tm.MemberTenantId equals t.Id
            where tm.AdminId == adminId && !tm.IsDeleted && !t.IsDeleted
            select new { tm, t }
        ).Take(10).ToListAsync(ct);

        foreach (var entry in standingMemberships)
        {
            if (results.Any(r => r.TenantId == entry.t.Id.ToString())) continue;
            var isExpired = entry.tm.ExpiresAt.HasValue && entry.tm.ExpiresAt.Value <= DateTime.UtcNow;
            results.Add(new SovereignClubMembershipProjection(
                entry.t.Id.ToString(),
                entry.t.Name,
                entry.t.Address ?? entry.t.Code,
                entry.tm.EffectiveRoleCode ?? primaryRoleName ?? "Member",
                isExpired ? "EXPIRED" : "ACTIVE",
                false
            ));
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignLinkedAthleteProjection>> GetLinkedAthletesAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var query = _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => !u.IsDeleted);
        if (tenantId.HasValue)
        {
            query = query.Where(u => u.TenantId == tenantId.Value);
        }

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Take(6)
            .ToListAsync(ct);

        return users.Select(u => new SovereignLinkedAthleteProjection(
            u.Id.ToString(),
            $"{u.FirstName} {u.LastName}".Trim() is { Length: > 0 } fullName ? fullName : u.Username,
            u.City ?? u.Country ?? "Academy Squad",
            u.Username,
            u.IsEmailVerified ? "CLEARED" : "PENDING",
            "Registered Athlete"
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SovereignRolePersonaProjection>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var roles = await _db.Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.IsActive && (r.TenantId == tenantId || r.TenantId == null))
            .OrderBy(r => r.Priority)
            .Take(8)
            .ToListAsync(ct);

        var roleIds = roles.Select(r => r.Id).ToList();
        var rolePerms = await (
            from rp in _db.RolePermissions.IgnoreQueryFilters().AsNoTracking()
            join p in _db.Permissions.IgnoreQueryFilters().AsNoTracking() on rp.PermissionId equals p.Id
            where roleIds.Contains(rp.RoleId) && !rp.IsDeleted && rp.IsActive && !p.IsDeleted
            select new { rp.RoleId, Code = p.Resource + "." + p.Action }
        ).ToListAsync(ct);

        var permsByRole = rolePerms
            .GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Code).Distinct().Take(12).ToList());

        return roles.Select(r => new SovereignRolePersonaProjection(
            r.Code,
            r.NameEn,
            r.TenantId.HasValue ? "Tenant Scope" : "Platform Scope",
            permsByRole.TryGetValue(r.Id, out var list) ? list : Array.Empty<string>()
        )).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveIdentityProviderNamesAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await _db.IdentityProviders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ip => !ip.IsDeleted && ip.EnabledForAdmins && (ip.TenantId == tenantId || ip.TenantId == null))
            .OrderBy(ip => ip.DisplayOrder)
            .Select(ip => $"{ip.Name} ({ip.Protocol.ToUpperInvariant()})")
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<SovereignResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var activeSessions = await _db.RefreshTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(rt => rt.AdminId == adminId && rt.RevokedAt == null && rt.ExpiresAt > now, ct);

        var pairedDevices = await _db.AdminDevices
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(d => d.AdminId == adminId && !d.IsDeleted, ct);

        var activePats = await _db.PersonalAccessTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(p => p.AdminId == adminId && !p.IsDeleted && p.RevokedAtUtc == null, ct);

        var tenantAdmins = await _db.Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct);

        var tenantRoles = await _db.Roles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(r => r.TenantId == tenantId && !r.IsDeleted, ct);

        return new SovereignResourceUsageCounts(
            activeSessions,
            pairedDevices,
            activePats,
            tenantAdmins,
            tenantRoles
        );
    }
}
