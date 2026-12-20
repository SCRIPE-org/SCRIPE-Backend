using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Shared slug-based retirement helpers for system menu items, preserving surviving child items
/// and active custom menu items that reuse a retired slug (SCRIPE-832 / PRRT_kwDORBfK4s7GqhaR).
/// </summary>
public static partial class MenuItemSeeder
{
    /// <summary>
    /// Safely retires the deferred Media Library placeholder menu items (<c>media</c> and
    /// <c>media-group</c>) and clears any persisted role landing targets referencing their slugs
    /// unless a live custom menu item owns the slug, while preserving backend media upload/download
    /// services under <c>Media.Enabled</c> (SCRIPE-832 / UX-DEC-09).
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static Task RetireLegacyMediaPlaceholderMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    ) => RetireSystemSlugsAsync(context, ["media", "media-group"], "Media placeholder", logger, ct);

    private static async Task RetireSystemSlugsAsync(
        IdentityDbContext context,
        string[] retiredSlugs,
        string label,
        ILogger logger,
        CancellationToken ct
    )
    {
        var normalizedSlugs = retiredSlugs.Select(s => s.ToLowerInvariant()).ToArray();
        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.IsSystem
                && !m.IsDeleted
                && (retiredSlugs.Contains(m.Slug) || normalizedSlugs.Contains(m.Slug.ToLower()))
            )
            .ToListAsync(ct);

        if (legacyItems.Count > 0)
        {
            var now = DateTime.UtcNow;
            var legacyById = legacyItems.ToDictionary(m => m.Id);
            var retiredIds = legacyById.Keys.ToList();

            var survivingChildren = await context
                .MenuItems.IgnoreQueryFilters()
                .Where(m =>
                    !m.IsDeleted
                    && m.ParentMenuItemId.HasValue
                    && retiredIds.Contains(m.ParentMenuItemId.Value)
                    && !retiredIds.Contains(m.Id)
                )
                .ToListAsync(ct);

            foreach (var child in survivingChildren)
            {
                child.ParentMenuItemId = ResolveSurvivingParentAndInheritConstraints(
                    child,
                    legacyById
                );
                child.ModifiedAt = now;
            }

            foreach (var item in legacyItems)
            {
                item.IsDeleted = true;
                item.IsActive = false;
                item.DeletedAt = now;
                item.ModifiedAt = now;
            }

            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "{Label} menu reconciliation complete: retired {Count} legacy menu items and reparented {ReparentedCount} surviving child item(s).",
                label,
                legacyItems.Count,
                survivingChildren.Count
            );
        }

        var liveCustomSlugs = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                !m.IsSystem
                && !m.IsDeleted
                && m.IsActive
                && (retiredSlugs.Contains(m.Slug) || normalizedSlugs.Contains(m.Slug.ToLower()))
            )
            .Select(m => m.Slug)
            .ToListAsync(ct);
        var liveCustomSlugSet = new HashSet<string>(
            liveCustomSlugs,
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var slug in retiredSlugs)
        {
            if (liveCustomSlugSet.Contains(slug))
            {
                logger.LogInformation(
                    "{Label} menu reconciliation preserved role landing targets for '{Slug}' because an active custom menu item owns it.",
                    label,
                    slug
                );
                continue;
            }

            await MigrateRetiredLandingTargetsAsync(context, slug, null, logger, ct);
        }
    }

    private static Guid? ResolveSurvivingParentAndInheritConstraints(
        MenuItem child,
        IReadOnlyDictionary<Guid, MenuItem> retiredById
    )
    {
        var visited = new HashSet<Guid>();
        var current = child.ParentMenuItemId;

        while (
            current.HasValue
            && visited.Add(current.Value)
            && retiredById.TryGetValue(current.Value, out var retiredParent)
        )
        {
            InheritRetiredParentConstraints(child, retiredParent);
            current = retiredParent.ParentMenuItemId;
        }

        return current;
    }

    private static void InheritRetiredParentConstraints(MenuItem child, MenuItem retiredParent)
    {
        if (!string.IsNullOrWhiteSpace(retiredParent.Resource))
        {
            if (string.IsNullOrWhiteSpace(child.Resource))
            {
                child.Resource = retiredParent.Resource;
            }
            else if (
                !string.Equals(
                    child.Resource,
                    retiredParent.Resource,
                    StringComparison.OrdinalIgnoreCase
                )
                && !child.Resource.Contains('|', StringComparison.Ordinal)
                && !retiredParent.Resource.Contains('|', StringComparison.Ordinal)
                && child.Resource.Length + retiredParent.Resource.Length + 1 <= 100
            )
            {
                child.Resource = $"{child.Resource}&{retiredParent.Resource}";
            }
        }

        if (
            string.IsNullOrWhiteSpace(child.FeatureFlag)
            && !string.IsNullOrWhiteSpace(retiredParent.FeatureFlag)
        )
        {
            child.FeatureFlag = retiredParent.FeatureFlag;
        }

        if (
            string.IsNullOrWhiteSpace(child.TenantScopeJson)
            && !string.IsNullOrWhiteSpace(retiredParent.TenantScopeJson)
        )
        {
            child.TenantScopeJson = retiredParent.TenantScopeJson;
        }

        child.RequiresTenantContext |= retiredParent.RequiresTenantContext;
        child.RequiresPlatformContext |= retiredParent.RequiresPlatformContext;
    }
}
