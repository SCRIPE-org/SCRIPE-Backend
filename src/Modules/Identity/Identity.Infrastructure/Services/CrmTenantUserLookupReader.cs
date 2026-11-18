using Core.Application.Abstractions.Crm;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cross-module tenant-scoped reader for active assignees (Admins and Users) and display names.
/// Explicitly rejects platform admins (<c>TenantId == null</c>), inactive records, soft-deleted rows,
/// and any identity outside <paramref name="tenantId"/>.
/// </summary>
public sealed class CrmTenantUserLookupReader : ICrmTenantUserLookupReader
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
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
        var searchTokens = normalizedSearch?
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? Array.Empty<string>();

        var results = new List<CrmAssigneeCandidateDto>(clampedLimit);
        var seenIds = new HashSet<Guid>();

        await AppendAdminCandidatesAsync(tenantId, searchTokens, includeEmailInSearch, clampedLimit, seenIds, results, ct);

        if (results.Count < clampedLimit)
        {
            var remaining = clampedLimit - results.Count;
            await AppendUserCandidatesAsync(tenantId, searchTokens, includeEmailInSearch, remaining, seenIds, results, ct);
        }

        if (results.Count == 0 && searchTokens.Length > 0 && normalizedSearch != null)
        {
            await TenantUserLookupQueryHelper.AppendFuzzyMatchesAsync(
                _dbContext, tenantId, normalizedSearch, includeEmailInSearch, clampedLimit, seenIds, results, ct
            );
        }

        return results.OrderBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase).Take(clampedLimit).ToList();
    }

    public async Task<bool> IsActiveUserInTenantAsync(Guid tenantId, Guid actorId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || actorId == Guid.Empty)
            return false;

        var adminExists = await _dbContext.Admins
            .AsNoTracking()
            .AnyAsync(a => a.Id == actorId && a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && a.IsActive, ct);

        if (adminExists)
            return true;

        return await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == actorId && u.TenantId == tenantId && !u.IsDeleted && u.IsActive, ct);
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

        var admins = await _dbContext.Admins
            .AsNoTracking()
            .Where(a => a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && distinctIds.Contains(a.Id))
            .Select(a => new { a.Id, a.FirstName, a.LastName, a.Username })
            .ToListAsync(ct);

        foreach (var a in admins)
            result[a.Id] = TenantUserLookupQueryHelper.BuildDisplayName(a.FirstName, a.LastName, a.Username);

        var missingIds = distinctIds.Where(id => !result.ContainsKey(id)).ToList();
        if (missingIds.Count > 0)
        {
            var users = await _dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenantId && !u.IsDeleted && missingIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FirstName, u.LastName, u.Username })
                .ToListAsync(ct);

            foreach (var u in users)
                result[u.Id] = TenantUserLookupQueryHelper.BuildDisplayName(u.FirstName, u.LastName, u.Username);
        }

        return result;
    }

    private async Task AppendAdminCandidatesAsync(
        Guid tenantId,
        string[] searchTokens,
        bool includeEmailInSearch,
        int clampedLimit,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var adminQuery = _dbContext.Admins
            .AsNoTracking()
            .Where(a => a.TenantId != null && a.TenantId == tenantId && !a.IsDeleted && a.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            adminQuery = adminQuery.Where(a =>
                (a.FirstName != null && a.FirstName.ToLower().Contains(token))
                || (a.LastName != null && a.LastName.ToLower().Contains(token))
                || a.Username.ToLower().Contains(token)
                || (includeEmailInSearch && a.Email != null && a.Email.ToLower().Contains(token))
                || a.AdminRoles.Any(ar => !ar.IsDeleted && (ar.Role.NameEn.ToLower().Contains(token) || ar.Role.Code.ToLower().Contains(token)))
            );
        }

        var adminRows = await adminQuery
            .OrderBy(a => a.FirstName).ThenBy(a => a.LastName).ThenBy(a => a.Username)
            .Take(clampedLimit)
            .Select(a => new
            {
                a.Id, a.FirstName, a.LastName, a.Username, a.Email,
                PrimaryRole = a.AdminRoles.Where(ar => !ar.IsDeleted).Select(ar => ar.Role.NameEn).FirstOrDefault(),
            })
            .ToListAsync(ct);

        foreach (var a in adminRows)
        {
            if (!seenIds.Add(a.Id)) continue;
            results.Add(new CrmAssigneeCandidateDto(
                a.Id, "user",
                TenantUserLookupQueryHelper.BuildDisplayName(a.FirstName, a.LastName, a.Username),
                string.IsNullOrWhiteSpace(a.PrimaryRole) ? "Workspace Member" : a.PrimaryRole,
                a.Email
            ));
        }
    }

    private async Task AppendUserCandidatesAsync(
        Guid tenantId,
        string[] searchTokens,
        bool includeEmailInSearch,
        int remaining,
        HashSet<Guid> seenIds,
        List<CrmAssigneeCandidateDto> results,
        CancellationToken ct
    )
    {
        var userQuery = _dbContext.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && !u.IsDeleted && u.IsActive);

        foreach (var tok in searchTokens)
        {
            var token = tok;
            userQuery = userQuery.Where(u =>
                (u.FirstName != null && u.FirstName.ToLower().Contains(token))
                || (u.LastName != null && u.LastName.ToLower().Contains(token))
                || u.Username.ToLower().Contains(token)
                || (includeEmailInSearch && u.Email != null && u.Email.ToLower().Contains(token))
            );
        }

        var userRows = await userQuery
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Username)
            .Take(remaining)
            .Select(u => new { u.Id, u.FirstName, u.LastName, u.Username, u.Email })
            .ToListAsync(ct);

        foreach (var u in userRows)
        {
            if (!seenIds.Add(u.Id)) continue;
            results.Add(new CrmAssigneeCandidateDto(
                u.Id, "user",
                TenantUserLookupQueryHelper.BuildDisplayName(u.FirstName, u.LastName, u.Username),
                "Member",
                u.Email
            ));
        }
    }
}
