using System.Security.Cryptography;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Cross-entity read projections for <see cref="SovereignAccountRepository"/>.
/// Split into partial file to keep each file focused and well under 300 lines.
/// </summary>
public sealed partial class SovereignAccountRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UserClubMembershipReadModel>> GetClubMembershipsAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetClubMembershipsAsync));
        var now = DateTime.UtcNow;
        var memberships = await _db
            .TenantMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.UserId == userId && !m.IsDeleted && (m.ExpiresAt == null || m.ExpiresAt > now)
            )
            .OrderBy(m => m.GrantedAt)
            .Take(20)
            .Select(m => new
            {
                m.Id,
                m.MemberTenantId,
                m.EffectiveRoleCode,
                m.GrantedAt,
                m.CreatedAt,
            })
            .ToListAsync(ct);

        var tenantIds = memberships.Select(m => m.MemberTenantId).Distinct().ToList();
        var tenants = await _db
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => tenantIds.Contains(t.Id) && !t.IsDeleted)
            .Select(t => new
            {
                t.Id,
                t.Name,
                t.Code,
                t.EditionName,
            })
            .ToDictionaryAsync(t => t.Id, ct);

        var result = new List<UserClubMembershipReadModel>();
        for (var i = 0; i < memberships.Count; i++)
        {
            var m = memberships[i];
            tenants.TryGetValue(m.MemberTenantId, out var t);
            result.Add(
                new UserClubMembershipReadModel(
                    m.Id,
                    m.MemberTenantId,
                    t?.Name ?? "Enterprise Organization",
                    t?.Code,
                    t?.EditionName ?? "sports-enterprise",
                    string.IsNullOrWhiteSpace(m.EffectiveRoleCode)
                        ? "Enterprise Operations User"
                        : m.EffectiveRoleCode,
                    i == 0,
                    m.GrantedAt != default ? m.GrantedAt : m.CreatedAt
                )
            );
        }

        if (result.Count == 0)
        {
            var user = await _db
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.Id == userId && !a.IsDeleted)
                .Select(a => new
                {
                    a.Id,
                    a.TenantId,
                    a.ClubAffiliation,
                    a.IsSuperUser,
                    a.CreatedAt,
                    TenantName = a.Tenant != null ? a.Tenant.Name : null,
                    TenantCode = a.Tenant != null ? a.Tenant.Code : null,
                    TenantEdition = a.Tenant != null ? a.Tenant.EditionName : null,
                })
                .FirstOrDefaultAsync(ct);

            if (user?.TenantId is Guid tid)
            {
                result.Add(
                    new UserClubMembershipReadModel(
                        user.Id,
                        tid,
                        user.TenantName ?? user.ClubAffiliation ?? "Enterprise Organization",
                        user.TenantCode ?? "enterprise",
                        user.TenantEdition ?? "sports-ultra",
                        user.IsSuperUser
                            ? "Tenant Owner / Super User"
                            : "Operations Operator",
                        true,
                        user.CreatedAt
                    )
                );
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantRolePersonaReadModel>> GetTenantRolePersonasAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetTenantRolePersonasAsync));
        var roles = await _db
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => !r.IsDeleted && (r.TenantId == tenantId || r.TenantId == null))
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.NameEn)
            .Take(20)
            .Select(r => new
            {
                r.Id,
                r.NameEn,
                r.DescriptionEn,
                r.IsSystem,
                PermissionCodes = r
                    .RolePermissions.Where(rp => !rp.IsDeleted && rp.Permission != null)
                    .Select(rp => rp.Permission.PermissionCode),
            })
            .ToListAsync(ct);

        return roles
            .Select(r => new TenantRolePersonaReadModel(
                r.Id,
                r.NameEn,
                r.DescriptionEn,
                r.IsSystem,
                r.PermissionCodes.Take(50).ToList()
            ))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<TenantResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetResourceUsageCountsAsync));
        var activeUsers = tenantId is null
            ? await _db
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(a => a.TenantId == null && !a.IsDeleted && a.IsActive, ct)
            : await _db
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(a => a.TenantId == tenantId && !a.IsDeleted && a.IsActive, ct);

        var activeRoles = tenantId is null
            ? await _db
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(r => r.TenantId == null && !r.IsDeleted && r.IsActive, ct)
            : await _db
                .Roles.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(
                    r => r.TenantId == tenantId && !r.IsSystem && !r.IsDeleted && r.IsActive,
                    ct
                );

        var activePasskeys = await _db
            .UserPasskeys.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(p => p.UserId == userId && !p.IsDeleted, ct);

        var activeBranches = tenantId is null
            ? 1
            : await _db
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(
                    t =>
                        (t.Id == tenantId || t.ParentTenantId == tenantId)
                        && !t.IsDeleted
                        && t.IsActive,
                    ct
                );

        return new TenantResourceUsageCounts(
            activeUsers,
            activeRoles,
            activeBranches,
            activePasskeys
        );
    }

    /// <inheritdoc />
    public async Task<string?> ResolveUserDisplayNameAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(ResolveUserDisplayNameAsync));
        var user = await _db
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == userId && !a.IsDeleted)
            .Select(a => new
            {
                a.FirstName,
                a.LastName,
                a.Username,
            })
            .FirstOrDefaultAsync(ct);

        if (user is null)
            return null;

        var full = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrWhiteSpace(full) ? user.Username : full;
    }

    private static string GenerateSupportPin()
    {
        var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
        return $"{pin / 1000:000}-{pin % 1000:000}";
    }
}
