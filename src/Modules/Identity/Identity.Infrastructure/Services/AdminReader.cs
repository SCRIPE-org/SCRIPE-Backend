using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default <see cref="IAdminReader"/>: delegates to <see cref="IAdminRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>admin.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>adminId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed. A system admin (TenantId is null) can never
/// match a caller-supplied tenantId, so it is never resolvable through this reader.
/// </summary>
public sealed class AdminReader : IAdminReader
{
    private readonly IAdminRepository _repository;
    private readonly IdentityDbContext? _context;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminReader"/>.
    /// </summary>
    public AdminReader(IAdminRepository repository, IdentityDbContext? context = null)
    {
        _repository = repository;
        _context = context;
    }

    /// <inheritdoc />
    public async Task<Result<AdminSummary>> GetByIdAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var admin = await _repository.GetByIdAsync(adminId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (admin is null || admin.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced admin was not found.");
        }

        return new AdminSummary(admin.Id, tenantId, admin.Username, admin.Email);
    }

    public async Task<IReadOnlyList<AdminSummary>> GetAdminsWithPermissionAsync(
        Guid tenantId,
        string permission,
        Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        if (_context is null || tenantId == Guid.Empty || string.IsNullOrWhiteSpace(permission))
        {
            return [];
        }

        var normalizedPermission = permission.Trim().ToLowerInvariant();
        var permResource = PermissionResourceNormalizer.ExtractResource(normalizedPermission);
        var permAction =
            normalizedPermission.Length > permResource.Length + 1
            && normalizedPermission.StartsWith(permResource + ".", StringComparison.Ordinal)
                ? normalizedPermission[(permResource.Length + 1)..]
                : string.Empty;

        if (string.IsNullOrEmpty(permResource) || string.IsNullOrEmpty(permAction))
        {
            return [];
        }

        var activeRoles = _context
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                !r.IsDeleted && r.IsActive && (r.TenantId == null || r.TenantId == tenantId)
            );

        var grantingRoleIds = await (
            from rp in _context.RolePermissions.IgnoreQueryFilters().AsNoTracking()
            join p in _context.Permissions.IgnoreQueryFilters().AsNoTracking()
                on rp.PermissionId equals p.Id
            join r in activeRoles on rp.RoleId equals r.Id
            where
                !rp.IsDeleted
                && rp.IsActive
                && !p.IsDeleted
                && p.Resource.ToLower() == permResource
                && p.Action.ToLower() == permAction
            select rp.RoleId
        )
            .Distinct()
            .ToListAsync(ct);

        var candidateAdmins = await (
            from a in _context.Admins.IgnoreQueryFilters().AsNoTracking()
            where
                a.TenantId == tenantId
                && !a.IsDeleted
                && a.IsActive
                && (
                    a.IsSuperAdmin
                    || a.IsProtected
                    || _context
                        .AdminRoles.IgnoreQueryFilters()
                        .Any(ar =>
                            ar.AdminId == a.Id
                            && !ar.IsDeleted
                            && ar.IsActive
                            && grantingRoleIds.Contains(ar.RoleId)
                            && (ar.TenantId == null || ar.TenantId == tenantId)
                        )
                )
            select a
        )
            .Distinct()
            .ToListAsync(ct);

        if (candidateAdmins.Count == 0)
        {
            return [];
        }

        if (!branchId.HasValue)
        {
            return candidateAdmins
                .Select(admin => new AdminSummary(admin.Id, tenantId, admin.Username, admin.Email))
                .ToList();
        }

        if (branchId.Value == Guid.Empty)
        {
            return [];
        }

        var restrictedAdminIds = candidateAdmins
            .Where(a => !a.IsSuperAdmin && !a.IsProtected)
            .Select(a => a.Id)
            .ToList();

        var overrideAdminIds = new HashSet<Guid>();
        var branchGrantedAdminIds = new HashSet<Guid>();

        if (restrictedAdminIds.Count > 0)
        {
            var overrideRoleIds = await (
                from rp in _context.RolePermissions.IgnoreQueryFilters().AsNoTracking()
                join p in _context.Permissions.IgnoreQueryFilters().AsNoTracking()
                    on rp.PermissionId equals p.Id
                join r in activeRoles on rp.RoleId equals r.Id
                where
                    !rp.IsDeleted
                    && rp.IsActive
                    && !p.IsDeleted
                    && p.Resource.ToLower() == "branches"
                    && p.Action.ToLower() == "scope-override"
                select rp.RoleId
            )
                .Distinct()
                .ToListAsync(ct);

            if (overrideRoleIds.Count > 0)
            {
                var overrideMatches = await _context
                    .AdminRoles.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(ar =>
                        restrictedAdminIds.Contains(ar.AdminId)
                        && !ar.IsDeleted
                        && ar.IsActive
                        && overrideRoleIds.Contains(ar.RoleId)
                        && (ar.TenantId == null || ar.TenantId == tenantId)
                    )
                    .Select(ar => ar.AdminId)
                    .Distinct()
                    .ToListAsync(ct);

                overrideAdminIds.UnionWith(overrideMatches);
            }

            var now = DateTime.UtcNow;
            var branchGrants = await _context
                .OperationalScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g =>
                    restrictedAdminIds.Contains(g.AdminId)
                    && g.TenantId == tenantId
                    && !g.IsDeleted
                    && !g.IsRevoked
                    && g.GrantedAt <= now
                    && g.TargetKind == Identity.Domain.Enums.OperationalScopeTargetKind.Branch
                    && g.TargetId == branchId.Value
                    && (g.ExpiresAt == null || g.ExpiresAt > now)
                )
                .Select(g => g.AdminId)
                .Distinct()
                .ToListAsync(ct);

            branchGrantedAdminIds.UnionWith(branchGrants);
        }

        var results = new List<AdminSummary>();
        foreach (var admin in candidateAdmins)
        {
            if (
                !admin.IsSuperAdmin
                && !admin.IsProtected
                && !overrideAdminIds.Contains(admin.Id)
                && !branchGrantedAdminIds.Contains(admin.Id)
            )
            {
                continue;
            }

            results.Add(new AdminSummary(admin.Id, tenantId, admin.Username, admin.Email));
        }

        return results;
    }
}
