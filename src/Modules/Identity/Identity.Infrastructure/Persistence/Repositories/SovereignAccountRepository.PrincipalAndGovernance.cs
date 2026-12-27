using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Principal separation, colleague lookup, and PAT lifecycle methods for
/// <see cref="SovereignAccountRepository"/>.
/// </summary>
public sealed partial class SovereignAccountRepository
{
    /// <inheritdoc />
    public async Task<PersonalAccessToken?> GetPersonalAccessTokenByIdAsync(
        Guid patId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(GetPersonalAccessTokenByIdAsync));
        return await _db
            .PersonalAccessTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == patId && !p.IsDeleted, ct);
    }

    /// <inheritdoc />
    public async Task<int> CountActivePlatformSuperUsersAsync(CancellationToken ct = default)
    {
        using var _ = BeginSovereignScope(nameof(CountActivePlatformSuperUsersAsync));
        return await _db
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(
                a =>
                    !a.IsDeleted
                    && a.IsActive
                    && a.TenantId == null
                    && (a.IsSuperUser || a.IsProtected),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<int> CountActiveTenantSuperUsersAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(CountActiveTenantSuperUsersAsync));
        return await _db
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(
                a =>
                    !a.IsDeleted
                    && a.IsActive
                    && a.TenantId == tenantId
                    && (a.IsSuperUser || a.IsProtected),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> SearchColleaguesAsync(
        Guid? tenantId,
        bool platformScope,
        Guid excludeUserId,
        string? search,
        int limit,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(SearchColleaguesAsync));
        var boundedLimit = Math.Clamp(limit, 1, 50);
        if (!platformScope && (!tenantId.HasValue || tenantId.Value == Guid.Empty))
        {
            return Array.Empty<global::Identity.Domain.Entities.User>();
        }

        var query = _db
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(a => a.UserRoles)
                .ThenInclude(ar => ar.Role)
            .Where(a => !a.IsDeleted && a.IsActive && a.Id != excludeUserId);

        query = platformScope
            ? query.Where(a => a.TenantId == null)
            : query.Where(a => a.TenantId == tenantId!.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                (a.FirstName != null && a.FirstName.ToLower().Contains(term))
                || (a.LastName != null && a.LastName.ToLower().Contains(term))
                || a.Username.ToLower().Contains(term)
                || a.Email.ToLower().Contains(term)
            );
        }

        return await query
            .OrderBy(a => a.FirstName)
            .ThenBy(a => a.LastName)
            .ThenBy(a => a.Username)
            .Take(boundedLimit)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<global::Identity.Domain.Entities.User?> ResolveDelegationTargetAsync(
        Guid? tenantId,
        bool platformScope,
        Guid callerUserId,
        Guid? targetUserId,
        string? identifier,
        CancellationToken ct = default
    )
    {
        using var _ = BeginSovereignScope(nameof(ResolveDelegationTargetAsync));
        if (!platformScope && (!tenantId.HasValue || tenantId.Value == Guid.Empty))
        {
            return null;
        }

        var query = _db
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted && a.IsActive && a.Id != callerUserId);

        query = platformScope
            ? query.Where(a => a.TenantId == null)
            : query.Where(a => a.TenantId == tenantId!.Value);

        if (targetUserId.HasValue && targetUserId.Value != Guid.Empty)
        {
            var id = targetUserId.Value;
            return await query.FirstOrDefaultAsync(a => a.Id == id, ct);
        }

        if (!string.IsNullOrWhiteSpace(identifier))
        {
            var normalized = identifier.Trim().ToLowerInvariant();
            return await query.FirstOrDefaultAsync(
                a => a.Email.ToLower() == normalized || a.Username.ToLower() == normalized,
                ct
            );
        }

        return null;
    }
}
