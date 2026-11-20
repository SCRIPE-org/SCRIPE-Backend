using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Contact-point search helper for email and phone fallback lookups during Party search.
/// </summary>
internal static class PartyContactPointSearchHelper
{
    public static async Task AppendContactPointMatchesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType? kindFilter,
        string term,
        bool includeEmail,
        bool includePhone,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        if ((!includeEmail && !includePhone) || candidateIds.Count >= take)
            return;

        var lowerTerm = term.ToLowerInvariant();
        var cpQuery = dbContext
            .ContactPoints.AsNoTracking()
            .Where(cp => cp.TenantId == tenantId && !cp.IsDeleted);

        if (includeEmail && !includePhone)
            cpQuery = cpQuery.Where(cp => cp.Type == ContactPointType.Email);
        else if (!includeEmail && includePhone)
            cpQuery = cpQuery.Where(cp => cp.Type == ContactPointType.Phone);
        else
            cpQuery = cpQuery.Where(cp =>
                cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone
            );

        if (kindFilter.HasValue)
        {
            cpQuery = cpQuery.Where(cp =>
                dbContext.Parties.Any(p =>
                    p.Id == cp.PartyId
                    && p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.IsActive
                    && p.Type == kindFilter.Value
                )
            );
        }

        var cpRows = await cpQuery
            .Where(cp =>
                EF.Functions.Like(cp.Value, $"%{lowerTerm}%")
                || EF.Functions.Like(cp.Value, $"%{term}%")
            )
            .Select(cp => cp.PartyId)
            .Distinct()
            .Take(take)
            .ToListAsync(cancellationToken);

        if (kindFilter.HasValue && cpRows.Count > 0)
        {
            foreach (var chunk in cpRows.Chunk(200))
            {
                var matchingKindIds = await dbContext
                    .Parties.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && p.Type == kindFilter.Value
                        && chunk.Contains(p.Id)
                    )
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken);
                foreach (var pid in matchingKindIds)
                    candidateIds.Add(pid);
            }
            return;
        }

        foreach (var pid in cpRows)
            candidateIds.Add(pid);
    }
}
