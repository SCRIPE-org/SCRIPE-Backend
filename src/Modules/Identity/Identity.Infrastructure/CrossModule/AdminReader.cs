using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.CrossModule;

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

    public AdminReader(IAdminRepository repository, IdentityDbContext? context = null)
    {
        _repository = repository;
        _context = context;
    }

    public async Task<Result<AdminSummary>> GetByIdAsync(Guid tenantId, Guid adminId, CancellationToken ct = default)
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
        CancellationToken ct = default)
    {
        if (_context is null || tenantId == Guid.Empty || string.IsNullOrWhiteSpace(permission))
        {
            return [];
        }

        var parts = permission.Split('.', 2);
        var permResource = parts[0];
        var permAction = parts.Length > 1 ? parts[1] : string.Empty;

        var grantingRoleIds = await (
            from rp in _context.RolePermissions.AsNoTracking()
            join p in _context.Permissions.AsNoTracking() on rp.PermissionId equals p.Id
            where !rp.IsDeleted && !p.IsDeleted
                  && ((p.Resource == permResource && p.Action == permAction) || p.Resource == permission)
            select rp.RoleId
        ).Distinct().ToListAsync(ct);

        var superRoleIds = await _context.Roles.AsNoTracking()
            .Where(r => !r.IsDeleted && (r.Code == "SUPER_ADMIN" || r.Code == "TENANT_ADMIN"))
            .Select(r => r.Id)
            .ToListAsync(ct);

        var allEligibleRoleIds = grantingRoleIds.Concat(superRoleIds).Distinct().ToList();

        var candidateAdmins = await (
            from a in _context.Admins.AsNoTracking().IgnoreQueryFilters()
            where a.TenantId == tenantId && !a.IsDeleted && a.IsActive
                  && (a.IsSuperAdmin || _context.AdminRoles.Any(ar =>
                      ar.AdminId == a.Id
                      && !ar.IsDeleted
                      && ar.IsActive
                      && allEligibleRoleIds.Contains(ar.RoleId)
                      && (ar.TenantId == null || ar.TenantId == tenantId)))
            select a
        ).Distinct().ToListAsync(ct);

        var results = new List<AdminSummary>();
        foreach (var admin in candidateAdmins)
        {
            if (branchId.HasValue && !admin.IsSuperAdmin)
            {
                var grants = await _context.OperationalScopeGrants.AsNoTracking()
                    .Where(g => g.AdminId == admin.Id && g.TenantId == tenantId && !g.IsRevoked
                                && (g.ExpiresAt == null || g.ExpiresAt > DateTime.UtcNow))
                    .ToListAsync(ct);

                if (grants.Count > 0)
                {
                    var hasBranchGrant = grants.Any(g => g.TargetId == branchId.Value);
                    if (!hasBranchGrant)
                        continue;
                }
            }

            results.Add(new AdminSummary(admin.Id, tenantId, admin.Username, admin.Email));
        }

        return results;
    }
}
