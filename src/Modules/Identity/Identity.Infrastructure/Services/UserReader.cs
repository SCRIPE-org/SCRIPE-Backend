using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default <see cref="IUserReader"/>: delegates to <see cref="IUserRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>user.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>userId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed. A system user (TenantId is null) can never
/// match a caller-supplied tenantId, so it is never resolvable through this reader.
/// </summary>
public sealed class UserReader : IUserReader
{
    private readonly IUserRepository _repository;
    private readonly IdentityDbContext? _context;

    /// <summary>
    /// Initializes a new instance of <see cref="UserReader"/>.
    /// </summary>
    public UserReader(IUserRepository repository, IdentityDbContext? context = null)
    {
        _repository = repository;
        _context = context;
    }

    /// <inheritdoc />
    public async Task<Result<UserSummary>> GetByIdAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    )
    {
        var user = await _repository.GetByIdAsync(userId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (user is null || user.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found.");
        }

        return new UserSummary(user.Id, tenantId, user.Username, user.Email);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetUnambiguousOperationalUserIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> candidateIds,
        CancellationToken ct = default
    )
    {
        var result = new HashSet<Guid>();
        if (_context is null || tenantId == Guid.Empty || candidateIds.Count == 0)
        {
            return result;
        }

        // Keep each IN predicate bounded for all supported database providers.
        foreach (var batch in candidateIds.Where(id => id != Guid.Empty).Distinct().Chunk(500))
        {
            var userIds = await _context
                .Users.AsNoTracking()
                .Where(user =>
                    user.TenantId == tenantId
                    && user.IsActive
                    && !user.IsDeleted
                    && batch.Contains(user.Id)
                    && !_context.CustomerAccounts.Any(account =>
                        account.TenantId == tenantId && account.Id == user.Id
                    )
                )
                .Select(user => user.Id)
                .ToListAsync(ct);

            result.UnionWith(userIds);
        }

        return result;
    }

    public async Task<IReadOnlyList<UserSummary>> GetUsersWithPermissionAsync(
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

        var candidateUsers = await (
            from a in _context.Users.IgnoreQueryFilters().AsNoTracking()
            where
                a.TenantId == tenantId
                && !a.IsDeleted
                && a.IsActive
                && (
                    a.IsSuperUser
                    || a.IsProtected
                    || _context
                        .UserRoles.IgnoreQueryFilters()
                        .Any(ar =>
                            ar.UserId == a.Id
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

        if (candidateUsers.Count == 0)
        {
            return [];
        }

        if (!branchId.HasValue)
        {
            return candidateUsers
                .Select(operationalUser => new UserSummary(operationalUser.Id, tenantId, operationalUser.Username, operationalUser.Email))
                .ToList();
        }

        if (branchId.Value == Guid.Empty)
        {
            return [];
        }

        var restrictedUserIds = candidateUsers
            .Where(a => !a.IsSuperUser && !a.IsProtected)
            .Select(a => a.Id)
            .ToList();

        var overrideUserIds = new HashSet<Guid>();
        var branchGrantedUserIds = new HashSet<Guid>();

        if (restrictedUserIds.Count > 0)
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
                    .UserRoles.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(ar =>
                        restrictedUserIds.Contains(ar.UserId)
                        && !ar.IsDeleted
                        && ar.IsActive
                        && overrideRoleIds.Contains(ar.RoleId)
                        && (ar.TenantId == null || ar.TenantId == tenantId)
                    )
                    .Select(ar => ar.UserId)
                    .Distinct()
                    .ToListAsync(ct);

                overrideUserIds.UnionWith(overrideMatches);
            }

            var now = DateTime.UtcNow;
            var branchGrants = await _context
                .OperationalScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g =>
                    restrictedUserIds.Contains(g.UserId)
                    && g.TenantId == tenantId
                    && !g.IsDeleted
                    && !g.IsRevoked
                    && g.GrantedAt <= now
                    && g.TargetKind == Identity.Domain.Enums.OperationalScopeTargetKind.Branch
                    && g.TargetId == branchId.Value
                    && (g.ExpiresAt == null || g.ExpiresAt > now)
                )
                .Select(g => g.UserId)
                .Distinct()
                .ToListAsync(ct);

            branchGrantedUserIds.UnionWith(branchGrants);
        }

        var results = new List<UserSummary>();
        foreach (var operationalUser in candidateUsers)
        {
            if (
                !operationalUser.IsSuperUser
                && !operationalUser.IsProtected
                && !overrideUserIds.Contains(operationalUser.Id)
                && !branchGrantedUserIds.Contains(operationalUser.Id)
            )
            {
                continue;
            }

            results.Add(new UserSummary(operationalUser.Id, tenantId, operationalUser.Username, operationalUser.Email));
        }

        return results;
    }
}
