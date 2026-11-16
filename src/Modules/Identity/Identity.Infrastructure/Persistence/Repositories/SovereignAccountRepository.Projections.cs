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
    public async Task<IReadOnlyList<AdminClubMembershipReadModel>> GetClubMembershipsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var memberships = await _db
            .TenantMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.AdminId == adminId && !m.IsDeleted && (m.ExpiresAt == null || m.ExpiresAt > now)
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

        var result = new List<AdminClubMembershipReadModel>();
        for (var i = 0; i < memberships.Count; i++)
        {
            var m = memberships[i];
            tenants.TryGetValue(m.MemberTenantId, out var t);
            result.Add(
                new AdminClubMembershipReadModel(
                    m.Id,
                    m.MemberTenantId,
                    t?.Name ?? "Enterprise Organization",
                    t?.Code,
                    t?.EditionName ?? "sports-enterprise",
                    string.IsNullOrWhiteSpace(m.EffectiveRoleCode)
                        ? "Enterprise Operations Admin"
                        : m.EffectiveRoleCode,
                    i == 0,
                    m.GrantedAt != default ? m.GrantedAt : m.CreatedAt
                )
            );
        }

        if (result.Count == 0)
        {
            var admin = await _db
                .Admins.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a => a.Id == adminId && !a.IsDeleted)
                .Select(a => new
                {
                    a.Id,
                    a.TenantId,
                    a.ClubAffiliation,
                    a.IsSuperAdmin,
                    a.CreatedAt,
                    TenantName = a.Tenant != null ? a.Tenant.Name : null,
                    TenantCode = a.Tenant != null ? a.Tenant.Code : null,
                    TenantEdition = a.Tenant != null ? a.Tenant.EditionName : null,
                })
                .FirstOrDefaultAsync(ct);

            if (admin?.TenantId is Guid tid)
            {
                result.Add(
                    new AdminClubMembershipReadModel(
                        admin.Id,
                        tid,
                        admin.TenantName ?? admin.ClubAffiliation ?? "Enterprise Organization",
                        admin.TenantCode ?? "enterprise",
                        admin.TenantEdition ?? "sports-ultra",
                        admin.IsSuperAdmin
                            ? "Tenant Owner / Super Admin"
                            : "Operations Administrator",
                        true,
                        admin.CreatedAt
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
                PermissionCodes = r.RolePermissions.Where(rp => !rp.IsDeleted && rp.Permission != null)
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
    public async Task<
        IReadOnlyList<AdminIdentityProviderLinkReadModel>
    > GetIdentityProvidersWithLinksAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var providers = await _db
            .IdentityProviders.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p =>
                !p.IsDeleted
                && p.IsActive
                && p.EnabledForAdmins
                && (p.TenantId == tenantId || p.TenantId == null)
            )
            .OrderBy(p => p.DisplayOrder)
            .Take(20)
            .ToListAsync(ct);

        var links = await _db
            .ExternalLogins.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.AdminId == adminId && !l.IsDeleted)
            .ToListAsync(ct);

        return providers
            .Select(p =>
            {
                var link = links.FirstOrDefault(l =>
                    l.IdentityProviderId == p.Id
                    || string.Equals(l.ProviderName, p.Slug, StringComparison.OrdinalIgnoreCase)
                );
                return new AdminIdentityProviderLinkReadModel(
                    p.Id,
                    p.Name,
                    p.Slug,
                    p.Protocol,
                    link is not null,
                    link?.ProviderKey,
                    link?.Email,
                    link?.LinkedAt ?? link?.CreatedAt
                );
            })
            .ToList();
    }

    /// <inheritdoc />
    public async Task<TenantResourceUsageCounts> GetResourceUsageCountsAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var activeAdmins =
            tenantId is null
                ? await _db
                    .Admins.IgnoreQueryFilters()
                    .AsNoTracking()
                    .CountAsync(a => a.TenantId == null && !a.IsDeleted && a.IsActive, ct)
                : await _db
                    .Admins.IgnoreQueryFilters()
                    .AsNoTracking()
                    .CountAsync(a => a.TenantId == tenantId && !a.IsDeleted && a.IsActive, ct);

        var activeRoles =
            tenantId is null
                ? await _db
                    .Roles.IgnoreQueryFilters()
                    .AsNoTracking()
                    .CountAsync(r => r.TenantId == null && !r.IsDeleted && r.IsActive, ct)
                : await _db
                    .Roles.IgnoreQueryFilters()
                    .AsNoTracking()
                    .CountAsync(
                        r =>
                            r.TenantId == tenantId
                            && !r.IsSystem
                            && !r.IsDeleted
                            && r.IsActive,
                        ct
                    );

        var activePasskeys = await _db
            .AdminPasskeys.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(p => p.AdminId == adminId && !p.IsDeleted, ct);

        var activeBranches =
            tenantId is null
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
            activeAdmins,
            activeRoles,
            activeBranches,
            activePasskeys
        );
    }

    /// <inheritdoc />
    public async Task<string?> ResolveAdminDisplayNameAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var admin = await _db
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == adminId && !a.IsDeleted)
            .Select(a => new
            {
                a.FirstName,
                a.LastName,
                a.Username,
            })
            .FirstOrDefaultAsync(ct);

        if (admin is null)
            return null;

        var full = $"{admin.FirstName} {admin.LastName}".Trim();
        return string.IsNullOrWhiteSpace(full) ? admin.Username : full;
    }

    private static string GenerateSupportPin()
    {
        var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
        return $"{pin / 1000:000}-{pin % 1000:000}";
    }
}
