using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Default <see cref="ISiteReader"/>: delegates to <see cref="ISiteRepository"/>, which
/// is already tenant-filtered at the DbContext level. The explicit
/// <c>site.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>siteId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class SiteReader : ISiteReader
{
    private readonly ISiteRepository _repository;

    public SiteReader(ISiteRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<SiteSummary>> GetByIdAsync(
        Guid tenantId,
        Guid siteId,
        CancellationToken ct = default
    )
    {
        var site = await _repository.GetByIdAsync(siteId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (site is null || site.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced site was not found.");
        }

        return new SiteSummary(site.Id, tenantId, site.Name, site.TimeZone, site.BranchId);
    }

    public async Task<IReadOnlyList<Result<SiteSummary>>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> siteIds,
        CancellationToken ct = default
    )
    {
        var distinctIds = siteIds.Distinct().ToList();
        if (distinctIds.Count == 0)
            return [];

        var query = _repository.AsNoTracking();
        var sites =
            await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                System.Linq.Queryable.Where(query, s => distinctIds.Contains(s.Id)),
                ct
            );

        var results = new List<Result<SiteSummary>>(distinctIds.Count);
        foreach (var id in distinctIds)
        {
            var site = sites.FirstOrDefault(s => s.Id == id);
            if (site is null || site.TenantId != tenantId)
            {
                results.Add(
                    Error.NotFound(ErrorCodes.NotFound, "The referenced site was not found.")
                );
            }
            else
            {
                results.Add(
                    new SiteSummary(site.Id, tenantId, site.Name, site.TimeZone, site.BranchId)
                );
            }
        }
        return results;
    }
}
