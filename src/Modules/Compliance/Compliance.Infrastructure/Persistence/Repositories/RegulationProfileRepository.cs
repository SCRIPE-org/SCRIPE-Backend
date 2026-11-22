using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core repository implementation for regulatory compliance profiles.
/// Provides queries for regulation codes and active profile definitions.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the RegulationProfileRepository type.
/// </summary>
public class RegulationProfileRepository(ComplianceDbContext context)
    : Repository<RegulationProfile, Guid>(context),
        IRegulationProfileRepository
{
    /// <summary>
    /// Retrieves a regulation profile matching the specified standard code without tracking.
    /// </summary>
    /// <param name="code">The standard regulation code (e.g., GDPR, CCPA, PDPL).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching regulation profile entity, or null if not found.</returns>
    public async Task<RegulationProfile?> GetByCodeAsync(
        string code,
        CancellationToken ct = default
    ) => await AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);

    /// <summary>
    /// Retrieves all currently active regulation profiles ordered alphabetically by name.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of active regulation profiles.</returns>
    public async Task<List<RegulationProfile>> GetAllActiveAsync(CancellationToken ct = default) =>
        await AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.Name).ToListAsync(ct);
}
