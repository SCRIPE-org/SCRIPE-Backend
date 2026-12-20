using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace API.Catalog;

public sealed partial class EssentialCatalogDiffService
{
    private async Task<CatalogDomainDiff> DiffWorkspacesAsync(
        IReadOnlyList<CatalogWorkspaceItem> codeWorkspaces,
        CancellationToken ct
    )
    {
        var dbWorkspaces = await _identityDb
            .Workspaces.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var dbByKey = new Dictionary<string, Workspace>(StringComparer.OrdinalIgnoreCase);
        foreach (var w in dbWorkspaces)
        {
            dbByKey.TryAdd(w.Key, w);
        }

        var missing = new List<CatalogDriftEntry>();
        var modified = new List<CatalogDriftEntry>();
        var renamed = new List<CatalogDriftEntry>();

        foreach (var ws in codeWorkspaces)
        {
            if (dbByKey.TryGetValue(ws.Key, out var existing))
            {
                if (!existing.IsSystem)
                    continue;

                var diffs = new List<string>();
                if (existing.IsDeleted || !existing.IsActive)
                    diffs.Add("inactive/deleted");
                if (existing.NameEn != ws.NameEn || existing.NameAr != ws.NameAr)
                    diffs.Add("Names");
                if (existing.FeatureFlag != ws.FeatureFlag)
                    diffs.Add($"FeatureFlag:{existing.FeatureFlag}->{ws.FeatureFlag}");
                if (
                    existing.HomeRoute != ws.HomeRoute
                    || existing.PlatformHomeRoute != ws.PlatformHomeRoute
                )
                    diffs.Add("Routes");
                if (existing.RequiredPermission != ws.RequiredPermission)
                    diffs.Add("RequiredPermission");

                if (diffs.Count > 0)
                    modified.Add(
                        new CatalogDriftEntry(ws.Key, "modified", string.Join(", ", diffs))
                    );
                continue;
            }

            var oldMatch = ws.RenamedFrom.FirstOrDefault(oldKey =>
                dbByKey.TryGetValue(oldKey, out var oldWs) && oldWs.IsSystem
            );
            if (oldMatch is not null)
                renamed.Add(
                    new CatalogDriftEntry(
                        ws.Key,
                        "renamed",
                        $"Migrates '{oldMatch}' -> '{ws.Key}'",
                        oldMatch
                    )
                );
            else
                missing.Add(
                    new CatalogDriftEntry(ws.Key, "missing", $"Workspace '{ws.NameEn}' ({ws.Type})")
                );
        }

        var activeKeys = codeWorkspaces
            .Select(w => w.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var renameSources = codeWorkspaces
            .SelectMany(w => w.RenamedFrom)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphaned = dbWorkspaces
            .Where(w =>
                w.IsSystem
                && !w.IsDeleted
                && !activeKeys.Contains(w.Key)
                && !renameSources.Contains(w.Key)
            )
            .Select(w => new CatalogDriftEntry(
                w.Key,
                "orphaned",
                $"System workspace '{w.NameEn}' absent from providers"
            ))
            .ToList();

        return new CatalogDomainDiff(
            "workspaces",
            codeWorkspaces.Count,
            dbWorkspaces.Count(w => w.IsActive && !w.IsDeleted),
            missing.Count,
            modified.Count,
            renamed.Count,
            orphaned.Count,
            missing,
            modified,
            renamed,
            orphaned
        );
    }

    private async Task<CatalogDomainDiff> DiffMenuItemsAsync(
        IReadOnlyList<CatalogMenuItem> codeMenus,
        CancellationToken ct
    )
    {
        var workspaces = await _identityDb
            .Workspaces.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var wsKeyById = workspaces.ToDictionary(w => w.Id, w => w.Key);
        var dbMenus = await _identityDb
            .MenuItems.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var dbBySlug = new Dictionary<string, MenuItem>(StringComparer.OrdinalIgnoreCase);
        var dbSlugById = new Dictionary<Guid, string>();

        foreach (var m in dbMenus)
        {
            dbBySlug.TryAdd(m.Slug, m);
            dbSlugById[m.Id] = m.Slug;
        }

        var missing = new List<CatalogDriftEntry>();
        var modified = new List<CatalogDriftEntry>();
        var renamed = new List<CatalogDriftEntry>();

        foreach (var item in codeMenus)
        {
            if (dbBySlug.TryGetValue(item.Slug, out var existing))
            {
                if (!existing.IsSystem)
                    continue;

                var diffs = new List<string>();
                if (existing.IsDeleted || !existing.IsActive)
                    diffs.Add("inactive/deleted");
                if (existing.Href != item.Route)
                    diffs.Add($"Route:{existing.Href}->{item.Route}");
                if (existing.Resource != item.Resource)
                    diffs.Add("Resource");
                if (existing.FeatureFlag != item.FeatureFlag)
                    diffs.Add("FeatureFlag");
                if (existing.NameEn != item.NameEn || existing.NameAr != item.NameAr)
                    diffs.Add("Names");

                var actualWs =
                    existing.WorkspaceId.HasValue
                    && wsKeyById.TryGetValue(existing.WorkspaceId.Value, out var wk)
                        ? wk
                        : null;
                if (!string.Equals(actualWs, item.WorkspaceKey, StringComparison.OrdinalIgnoreCase))
                    diffs.Add($"Workspace:{actualWs}->{item.WorkspaceKey}");

                var actualParent =
                    existing.ParentMenuItemId.HasValue
                    && dbSlugById.TryGetValue(existing.ParentMenuItemId.Value, out var ps)
                        ? ps
                        : null;
                if (
                    !string.Equals(
                        actualParent,
                        item.ParentSlug,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    diffs.Add($"Parent:{actualParent ?? "<root>"}->{item.ParentSlug ?? "<root>"}");

                if (diffs.Count > 0)
                    modified.Add(
                        new CatalogDriftEntry(item.Slug, "modified", string.Join(", ", diffs))
                    );
                continue;
            }

            var oldMatch = item.RenamedFrom.FirstOrDefault(oldSlug =>
                dbBySlug.TryGetValue(oldSlug, out var oldM) && oldM.IsSystem
            );
            if (oldMatch is not null)
                renamed.Add(
                    new CatalogDriftEntry(
                        item.Slug,
                        "renamed",
                        $"Migrates '{oldMatch}' -> '{item.Slug}'",
                        oldMatch
                    )
                );
            else
                missing.Add(
                    new CatalogDriftEntry(
                        item.Slug,
                        "missing",
                        $"Workspace={item.WorkspaceKey}, Route={item.Route ?? "(group)"}"
                    )
                );
        }

        var activeSlugs = codeMenus.Select(m => m.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var renameSources = codeMenus
            .SelectMany(m => m.RenamedFrom)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphaned = dbMenus
            .Where(m =>
                m.IsSystem
                && !m.IsDeleted
                && !activeSlugs.Contains(m.Slug)
                && !renameSources.Contains(m.Slug)
            )
            .Select(m => new CatalogDriftEntry(
                m.Slug,
                "orphaned",
                $"System menu absent from providers (Href={m.Href ?? "(none)"})"
            ))
            .ToList();

        return new CatalogDomainDiff(
            "menu_items",
            codeMenus.Count,
            dbMenus.Count(m => m.IsActive && !m.IsDeleted),
            missing.Count,
            modified.Count,
            renamed.Count,
            orphaned.Count,
            missing,
            modified,
            renamed,
            orphaned
        );
    }
}
