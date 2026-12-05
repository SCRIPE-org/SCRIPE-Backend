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
public static partial class WorkspaceSeeder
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
    /// <param name="pruneOrphans">When true, soft-retires orphaned system workspaces absent from providers.</param>
    /// <returns>A task representing the asynchronous synchronization operation.</returns>
    public static async Task SyncAsync(
        IdentityDbContext context,
        IEnumerable<IModuleMenuProvider> providers,
        ILogger logger,
        CancellationToken ct,
        bool pruneOrphans = false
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

        var existingByKey = new Dictionary<string, Workspace>(StringComparer.OrdinalIgnoreCase);
        foreach (var ws in existingWorkspaces)
        {
            existingByKey.TryAdd(ws.Key, ws);
        }

        var inserted = 0;
        var updated = 0;
        var renamed = 0;
        var retired = 0;
        var now = DateTime.UtcNow;

        foreach (var def in definitions)
        {
            if (
                !existingByKey.ContainsKey(def.Key)
                && def.RenamedFrom is { Count: > 0 }
                && TryFindOldWorkspace(def.RenamedFrom, existingByKey, out var renameSource)
            )
            {
                var oldKey = renameSource!.Key;
                existingByKey.Remove(oldKey);
                renameSource.Key = def.Key;
                renameSource.ModifiedAt = now;
                existingByKey[def.Key] = renameSource;
                renamed++;
                logger.LogInformation(
                    "WorkspaceSeeder: renamed system workspace '{OldKey}' -> '{NewKey}' preserving menu links.",
                    oldKey,
                    def.Key
                );
            }

            if (existingByKey.TryGetValue(def.Key, out var existing))
            {
                if (existing.IsSystem && ReconcileExistingWorkspace(existing, def, now))
                {
                    updated++;
                }
            }
            else
            {
                var workspace = CreateWorkspace(def, now);
                await context.Workspaces.AddAsync(workspace, ct);
                existingByKey[workspace.Key] = workspace;
                inserted++;
            }

            if (
                def.RenamedFrom is { Count: > 0 }
                && existingByKey.TryGetValue(def.Key, out var activeWorkspace)
            )
            {
                retired += await MergeAndRetireOldWorkspacesAsync(
                    context,
                    def.RenamedFrom,
                    activeWorkspace,
                    existingByKey,
                    now,
                    ct
                );
            }
        }

        var activeKeys = definitions.Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        retired += await ReconcileOrphanWorkspacesAsync(
            context,
            existingWorkspaces,
            activeKeys,
            pruneOrphans,
            now,
            logger,
            ct
        );

        if (inserted > 0 || updated > 0 || renamed > 0 || retired > 0)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Workspace sync complete: {Inserted} inserted, {Updated} updated, {Renamed} renamed, {Retired} retired, {Total} total",
                inserted,
                updated,
                renamed,
                retired,
                definitions.Count
            );
        }
        else
        {
            logger.LogDebug("Workspace sync: all {Total} workspaces up-to-date", definitions.Count);
        }
    }
}
