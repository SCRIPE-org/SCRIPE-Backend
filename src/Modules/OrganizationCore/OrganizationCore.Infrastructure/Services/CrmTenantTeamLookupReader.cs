using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Cross-module tenant-scoped reader for active organizational teams eligible for CRM assignment.
/// Strictly enforces <c>t.TenantId != null &amp;&amp; t.TenantId == tenantId</c>, <c>!t.IsDeleted</c>, and <c>t.IsActive</c>.
/// </summary>
public sealed class CrmTenantTeamLookupReader : ICrmTenantTeamLookupReader
{
    private readonly OrganizationCoreDbContext _dbContext;

    public CrmTenantTeamLookupReader(OrganizationCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveTeamsAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Array.Empty<CrmAssigneeCandidateDto>();
        }

        var clampedLimit = Math.Clamp(limit, 1, 50);
        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim().ToLowerInvariant();

        var query = _dbContext
            .Teams.AsNoTracking()
            .Where(t =>
                t.TenantId != null
                && t.TenantId == tenantId
                && !t.IsDeleted
                && t.IsActive
            );

        if (normalizedSearch != null)
        {
            query = query.Where(t =>
                t.Name.ToLower().Contains(normalizedSearch)
                || (
                    t.DepartmentNavigation != null
                    && t.DepartmentNavigation.Name.ToLower().Contains(normalizedSearch)
                )
            );
        }

        var matches = await query
            .OrderBy(t => t.Name)
            .Take(clampedLimit)
            .Select(t => new
            {
                t.Id,
                t.Name,
                DepartmentName = t.DepartmentNavigation != null ? t.DepartmentNavigation.Name : null,
            })
            .ToListAsync(ct);

        return matches
            .Select(t => new CrmAssigneeCandidateDto(
                t.Id,
                "team",
                t.Name,
                t.DepartmentName
            ))
            .ToList();
    }

    public async Task<bool> IsActiveTeamInTenantAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || teamId == Guid.Empty)
        {
            return false;
        }

        return await _dbContext
            .Teams.AsNoTracking()
            .AnyAsync(
                t =>
                    t.Id == teamId
                    && t.TenantId != null
                    && t.TenantId == tenantId
                    && !t.IsDeleted
                    && t.IsActive,
                ct
            );
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetTeamDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || teamIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var distinctIds = teamIds.Where(id => id != Guid.Empty).Distinct().Take(200).ToList();
        if (distinctIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await _dbContext
            .Teams.AsNoTracking()
            .Where(t =>
                t.TenantId != null
                && t.TenantId == tenantId
                && !t.IsDeleted
                && distinctIds.Contains(t.Id)
            )
            .ToDictionaryAsync(t => t.Id, t => t.Name, ct);
    }
}
