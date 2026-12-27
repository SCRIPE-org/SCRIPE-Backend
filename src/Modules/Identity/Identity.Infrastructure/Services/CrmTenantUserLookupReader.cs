using Core.Application.Abstractions.Crm;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Inter-module tenant-scoped reader for active assignees (Users and CustomerAccounts) and display names.
/// Explicitly rejects platform users (<c>TenantId == null</c>), inactive records, soft-deleted rows,
/// and any identity outside <c>tenantId</c>.
/// </summary>
public sealed partial class CrmTenantUserLookupReader : ICrmTenantUserLookupReader
{
    private readonly IdentityDbContext _dbContext;

    public CrmTenantUserLookupReader(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    ) => SearchActiveUsersAsync(tenantId, search, limit, true, ct);

    public async Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        bool includeEmailInSearch,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
            return Array.Empty<CrmAssigneeCandidateDto>();

        var clampedLimit = Math.Clamp(limit, 1, 50);
        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim().ToLowerInvariant();
        var searchTokens =
            normalizedSearch?.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            ) ?? Array.Empty<string>();

        var results = new List<CrmAssigneeCandidateDto>(clampedLimit);
        var seenIds = new HashSet<Guid>();

        await AppendUserCandidatesAsync(
            tenantId,
            searchTokens,
            includeEmailInSearch,
            clampedLimit,
            seenIds,
            results,
            ct
        );

        if (results.Count < clampedLimit)
        {
            var remaining = clampedLimit - results.Count;
            await AppendCustomerAccountCandidatesAsync(
                tenantId,
                searchTokens,
                includeEmailInSearch,
                remaining,
                seenIds,
                results,
                ct
            );
        }

        if (results.Count == 0 && searchTokens.Length > 0 && normalizedSearch != null)
        {
            await TenantUserLookupQueryHelper.AppendFuzzyMatchesAsync(
                _dbContext,
                tenantId,
                normalizedSearch,
                includeEmailInSearch,
                clampedLimit,
                seenIds,
                results,
                ct
            );
        }

        return results
            .OrderBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Take(clampedLimit)
            .ToList();
    }

    public async Task<bool> IsActiveUserInTenantAsync(
        Guid tenantId,
        Guid actorId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || actorId == Guid.Empty)
            return false;

        var userExists = await _dbContext
            .Users.AsNoTracking()
            .AnyAsync(
                a =>
                    a.Id == actorId
                    && a.TenantId != null
                    && a.TenantId == tenantId
                    && !a.IsDeleted
                    && a.IsActive,
                ct
            );

        if (userExists)
            return true;

        return await _dbContext
            .CustomerAccounts.AsNoTracking()
            .AnyAsync(
                u => u.Id == actorId && u.TenantId == tenantId && !u.IsDeleted && u.IsActive,
                ct
            );
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> actorIds,
        CancellationToken ct = default
    )
    {
        var result = new Dictionary<Guid, string>();
        if (tenantId == Guid.Empty || actorIds.Count == 0)
            return result;

        var distinctIds = actorIds.Where(id => id != Guid.Empty).Distinct().Take(200).ToList();
        if (distinctIds.Count == 0)
            return result;

        var users = await _dbContext
            .Users.AsNoTracking()
            .Where(a =>
                a.TenantId != null
                && a.TenantId == tenantId
                && !a.IsDeleted
                && distinctIds.Contains(a.Id)
            )
            .Select(a => new
            {
                a.Id,
                a.FirstName,
                a.LastName,
                a.Username,
            })
            .ToListAsync(ct);

        foreach (var a in users)
            result[a.Id] = TenantUserLookupQueryHelper.BuildDisplayName(
                a.FirstName,
                a.LastName,
                a.Username
            );

        var missingIds = distinctIds.Where(id => !result.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
        {
            var customerAccounts = await _dbContext
                .CustomerAccounts.AsNoTracking()
                .Where(u => u.TenantId == tenantId && !u.IsDeleted && missingIds.Contains(u.Id))
                .Select(u => new
                {
                    u.Id,
                    u.FirstName,
                    u.LastName,
                    u.Username,
                })
                .ToListAsync(ct);

            foreach (var u in customerAccounts)
                result[u.Id] = TenantUserLookupQueryHelper.BuildDisplayName(
                    u.FirstName,
                    u.LastName,
                    u.Username
                );
        }

        return result;
    }
}
