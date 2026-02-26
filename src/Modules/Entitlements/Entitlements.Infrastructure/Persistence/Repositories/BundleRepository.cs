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
    /// Atomically replace ALL permission + feature rules for a bundle.
    /// Uses raw SQL DELETE (bypasses soft-delete interceptor) + EF Add for new rows.
    /// </summary>
    public async Task ReplaceRulesAsync(
        Guid bundleId,
        IReadOnlyList<(string PermissionCode, string Mode)> permissionRules,
        IReadOnlyList<(string FeatureName, string Value)> featureRules,
        CancellationToken ct = default
    )
    {
        // 1. Hard-delete ALL existing rules via raw SQL (bypasses soft-delete interceptor)
        await Context.Database.ExecuteSqlRawAsync(
            "DELETE FROM \"BundlePermissionRules\" WHERE \"BundleId\" = {0}",
            new object[] { bundleId },
            ct
        );
        await Context.Database.ExecuteSqlRawAsync(
            "DELETE FROM \"BundleFeatureRules\" WHERE \"BundleId\" = {0}",
            new object[] { bundleId },
            ct
        );

        // 2. Insert new rules via EF (gets proper audit fields through SaveChanges interceptor)
        foreach (var (permCode, mode) in permissionRules)
        {
            Context
                .Set<BundlePermissionRule>()
                .Add(
                    new BundlePermissionRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundleId,
                        PermissionCode = permCode,
                        Mode = mode,
                        IsActive = true,
                    }
                );
        }

        foreach (var (featName, value) in featureRules)
        {
            Context
                .Set<BundleFeatureRule>()
                .Add(
                    new BundleFeatureRule
                    {
                        Id = Guid.NewGuid(),
                        BundleId = bundleId,
                        FeatureName = featName,
                        Value = value,
                        IsActive = true,
                    }
                );
        }
    }
}
