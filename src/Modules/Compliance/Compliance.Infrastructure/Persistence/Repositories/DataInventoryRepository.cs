using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence;
using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository managing GDPR Article 30 Records of Processing Activities (ROPA) data inventory items.
/// Maps entity fields across modules to data categories, retention rules, and legal bases.
/// </summary>
/// <param name="context">The compliance module database context.</param>
/// <summary>
/// Represents the DataInventoryRepository type.
/// </summary>
public class DataInventoryRepository(ComplianceDbContext context)
    : Repository<DataInventoryItem, Guid>(context),
        IDataInventoryRepository
{
    /// <summary>
    /// Retrieves all data inventory items registered for a specific module name.
    /// </summary>
    /// <param name="moduleName">The system module name (e.g., Identity, HRMS, CustomFields).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>List of data inventory items ordered by entity name.</returns>
    public async Task<List<DataInventoryItem>> GetByModuleAsync(
        string moduleName,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(i => i.ModuleName == moduleName)
            .OrderBy(i => i.EntityName)
            .ToListAsync(ct);

    /// <summary>
    /// Executes a server-side paginated query against data inventory items using an Ardalis specification predicate.
    /// Returns both the projected items and total count to avoid full in-memory table scans.
    /// </summary>
    /// <param name="spec">Specification predicate defining filter conditions.</param>
    /// <param name="page">Page index (1-based).</param>
    /// <param name="pageSize">Number of items per page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Tuple containing paginated items and total matching count.</returns>
    public async Task<(IReadOnlyList<DataInventoryItem> Items, int Total)> ListPagedAsync(
        ISpecification<DataInventoryItem> spec,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(spec.ToExpression());
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(i => i.ModuleName)
            .ThenBy(i => i.EntityName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    /// <summary>
    /// Upserts a collection of data inventory items, matching existing entries by tenant, module, entity, and field.
    /// </summary>
    /// <param name="items">Collection of data inventory items to synchronize.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task BulkUpsertAsync(
        IEnumerable<DataInventoryItem> items,
        CancellationToken ct = default
    )
    {
        foreach (var item in items)
        {
            var existing = await context
                .Set<DataInventoryItem>()
                .FirstOrDefaultAsync(
                    i =>
                        i.TenantId == item.TenantId
                        && i.ModuleName == item.ModuleName
                        && i.EntityName == item.EntityName
                        && i.FieldName == item.FieldName,
                    ct
                );
            if (existing is null)
            {
                await context.Set<DataInventoryItem>().AddAsync(item, ct);
            }
            else
            {
                existing.Description = item.Description;
                existing.DataCategory = item.DataCategory;
                existing.IsAnonymizedOnErasure = item.IsAnonymizedOnErasure;
                existing.IsIncludedInExport = item.IsIncludedInExport;
                existing.LegalBasis = item.LegalBasis;
                existing.IsActive = item.IsActive;
            }
        }
    }
}
