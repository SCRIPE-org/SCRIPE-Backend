using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Bundle repository implementation.
/// </summary>
public class BundleRepository : Repository<Bundle, Guid>, IBundleRepository
{
    public BundleRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Bundle> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(b => b.PermissionRules.Where(r => !r.IsDeleted))
            .Include(b => b.FeatureRules.Where(r => !r.IsDeleted))
            .Where(new NotDeletedSpec<Bundle>());

        if (!string.IsNullOrEmpty(search))
            query = query.Where(b =>
                b.Name.Contains(search)
                || (b.DisplayNameEn != null && b.DisplayNameEn.Contains(search))
                || (b.DisplayNameAr != null && b.DisplayNameAr.Contains(search))
            );

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(b => b.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                b =>
                    b.Name == name
                    && !b.IsDeleted
                    && (!excludeId.HasValue || b.Id != excludeId.Value),
                ct
            );
    }

    public async Task<Bundle?> GetWithRulesAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(b => b.PermissionRules.Where(r => !r.IsDeleted))
            .Include(b => b.FeatureRules.Where(r => !r.IsDeleted))
            .Include(b => b.EditionBundles.Where(eb => !eb.IsDeleted))
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, ct);
    }

    /// <summary>
    /// Get bundle by ID with tracked PermissionRules and FeatureRules loaded.
    /// Required for UpdateBundleCommandHandler to properly replace rules.
    /// </summary>
    public override async Task<Bundle?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .Include(b => b.PermissionRules.Where(r => !r.IsDeleted))
            .Include(b => b.FeatureRules.Where(r => !r.IsDeleted))
            .Where(e => !e.IsDeleted)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    /// <summary>
    /// Physically hard-delete a child rule entity using raw SQL.
    /// This bypasses the SaveChanges soft-delete interceptor, which would
    /// otherwise convert the delete to a soft-delete (IsDeleted=true),
    /// violating the UNIQUE index on {BundleId, PermissionCode/FeatureName}.
    /// </summary>
    public void HardDeleteRule<T>(T rule)
        where T : class
    {
        // Detach so it won't be touched by change tracker / interceptor
        var entry = Context.Entry(rule);
        var id = entry.Property("Id").CurrentValue;
        entry.State = Microsoft.EntityFrameworkCore.EntityState.Detached;

        var tableName =
            typeof(T) == typeof(BundlePermissionRule)
                ? "\"BundlePermissionRules\""
                : "\"BundleFeatureRules\"";

        Context.Database.ExecuteSqlRaw($"DELETE FROM {tableName} WHERE \"Id\" = {{0}}", id!);
    }
}
