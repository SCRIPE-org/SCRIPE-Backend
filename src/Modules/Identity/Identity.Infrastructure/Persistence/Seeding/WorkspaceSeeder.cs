using Core.Application.Abstractions.Seeding;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Smart workspace seeder — syncs workspace definitions from all registered
/// IModuleMenuProvider instances on every startup.
///
/// Strategy: upsert by Key (stable natural key).
/// • New workspaces → inserted (IsSystem = true)
/// • Existing workspaces → NameEn/NameAr/Icon/SortOrder/Color updated from provider
///   but ONLY if IsSystem = true (admin-customized workspaces are preserved)
/// • Custom workspaces (IsSystem = false) → never modified by this seeder
///
/// SortOrder: if providers declare the same SortOrder, they are ordered
/// deterministically by primary owner and module name. Duplicate Keys are de-duplicated
/// deterministically by primary workspace owner (Identity for "admin", Hrms for "hrms",
/// Venue for "venue") regardless of DI registration order; all providers contribute
/// menu items to the same workspace.
/// </summary>
public static class WorkspaceSeeder
{
    private static readonly Dictionary<string, string> PrimaryWorkspaceOwners = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["admin"] = "Identity",
        ["hrms"] = "Hrms",
        ["venue"] = "Venue",
    };

    /// <summary>
    /// Deterministically resolves one canonical <see cref="WorkspaceDefinition"/> per workspace key,
    /// selecting the primary owner definition regardless of DI registration order.
    /// </summary>
    /// <param name="providers">All registered module menu providers.</param>
    /// <returns>The deduplicated list of canonical workspace definitions ordered by SortOrder and Key.</returns>
    public static IReadOnlyList<WorkspaceDefinition> ResolveCanonicalDefinitions(
        IEnumerable<IModuleMenuProvider> providers
    )
    {
        ArgumentNullException.ThrowIfNull(providers);

        return providers
            .GroupBy(p => p.Workspace.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var key = group.Key;
                PrimaryWorkspaceOwners.TryGetValue(key, out var explicitOwner);
                var keyCompact = key.Replace("-", string.Empty, StringComparison.Ordinal);

                return group
                    .OrderBy(p =>
                        explicitOwner is not null
                        && string.Equals(
                            p.ModuleName,
                            explicitOwner,
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? 0
                        : string.Equals(
                            p.ModuleName,
                            keyCompact,
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? 1
                        : 2
                    )
                    .ThenBy(p => p.GetMenuItems().Count > 0 ? 0 : 1)
                    .ThenBy(p => p.ModuleName, StringComparer.OrdinalIgnoreCase)
                    .First()
                    .Workspace;
            })
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Synchronizes system workspace definitions from all registered menu providers.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="providers">All registered module menu providers.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous synchronization operation.</returns>
    public static async Task SyncAsync(
        IdentityDbContext context,
        IEnumerable<IModuleMenuProvider> providers,
        ILogger logger,
        CancellationToken ct
    )
    {
        // Collect unique workspace definitions deterministically by primary owner.
        var definitions = ResolveCanonicalDefinitions(providers);

        if (definitions.Count == 0)
        {
            logger.LogDebug("WorkspaceSeeder: no providers registered, skipping");
            return;
        }

        // Load existing workspaces (including soft-deleted for upsert safety)
        var existingWorkspaces = await context.Workspaces.IgnoreQueryFilters().ToListAsync(ct);

        var existingByKey = existingWorkspaces.ToDictionary(
            w => w.Key,
            StringComparer.OrdinalIgnoreCase
        );

        var inserted = 0;
        var updated = 0;

        foreach (var def in definitions)
        {
            if (existingByKey.TryGetValue(def.Key, out var existing))
            {
                // Only update system-managed workspaces (preserve admin customizations)
                if (!existing.IsSystem)
                    continue;

                var changed = false;

                if (existing.NameEn != def.NameEn)
                {
                    existing.NameEn = def.NameEn;
                    changed = true;
                }
                if (existing.NameAr != def.NameAr)
                {
                    existing.NameAr = def.NameAr;
                    changed = true;
                }
                if (existing.Icon != def.Icon)
                {
                    existing.Icon = def.Icon;
                    changed = true;
                }
                if (existing.SortOrder != def.SortOrder)
                {
                    existing.SortOrder = def.SortOrder;
                    changed = true;
                }

                // Only update colors if explicitly declared by the provider (non-null overrides defaults)
                if (def.ColorHue.HasValue && existing.ColorHue != def.ColorHue)
                {
                    existing.ColorHue = def.ColorHue;
                    changed = true;
                }
                if (def.ColorChroma.HasValue && existing.ColorChroma != def.ColorChroma)
                {
                    existing.ColorChroma = def.ColorChroma;
                    changed = true;
                }

                // Sync workspace type classification (admin vs module)
                var targetType =
                    def.Type == Core.Application.Abstractions.Seeding.WorkspaceType.Module
                        ? Identity.Domain.Entities.WorkspaceType.Module
                        : Identity.Domain.Entities.WorkspaceType.Admin;
                if (existing.Type != targetType)
                {
                    existing.Type = targetType;
                    changed = true;
                }

                if (existing.FeatureFlag != def.FeatureFlag)
                {
                    existing.FeatureFlag = def.FeatureFlag;
                    changed = true;
                }

                if (existing.HomeRoute != def.HomeRoute)
                {
                    existing.HomeRoute = def.HomeRoute;
                    changed = true;
                }

                if (existing.PlatformHomeRoute != def.PlatformHomeRoute)
                {
                    existing.PlatformHomeRoute = def.PlatformHomeRoute;
                    changed = true;
                }

                // Sync RequiredPermission (Gate 4 — explicit workspace access permission)
                if (existing.RequiredPermission != def.RequiredPermission)
                {
                    existing.RequiredPermission = def.RequiredPermission;
                    changed = true;
                }

                // Sync context scope (Both / PlatformOnly / TenantOnly)
                var targetContextScope = (Identity.Domain.Entities.WorkspaceContextScope)
                    (int)def.ContextScope;
                if (existing.ContextScope != targetContextScope)
                {
                    existing.ContextScope = targetContextScope;
                    changed = true;
                }

                // Restore soft-deleted system workspaces
                if (existing.IsDeleted)
                {
                    existing.IsDeleted = false;
                    existing.DeletedAt = null;
                    changed = true;
                }

                if (changed)
                    updated++;
            }
            else
            {
                // New workspace declared by a provider
                var workspace = new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = def.Key,
                    NameEn = def.NameEn,
                    NameAr = def.NameAr,
                    Icon = def.Icon,
                    SortOrder = def.SortOrder,
                    Type =
                        def.Type == Core.Application.Abstractions.Seeding.WorkspaceType.Module
                            ? Identity.Domain.Entities.WorkspaceType.Module
                            : Identity.Domain.Entities.WorkspaceType.Admin,
                    IsSystem = true,
                    IsEnabled = true,
                    ColorHue = def.ColorHue,
                    ColorChroma = def.ColorChroma,
                    FeatureFlag = def.FeatureFlag,
                    HomeRoute = def.HomeRoute,
                    PlatformHomeRoute = def.PlatformHomeRoute,
                    ContextScope = (Identity.Domain.Entities.WorkspaceContextScope)
                        (int)def.ContextScope,
                    RequiredPermission = def.RequiredPermission,
                    CreatedAt = DateTime.UtcNow,
                };

                await context.Workspaces.AddAsync(workspace, ct);
                inserted++;
            }
        }

        if (inserted > 0 || updated > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Workspace sync complete: {Inserted} inserted, {Updated} updated, {Total} total",
                inserted,
                updated,
                definitions.Count
            );
        }
        else
        {
            logger.LogDebug("Workspace sync: all {Total} workspaces up-to-date", definitions.Count);
        }
    }
}
