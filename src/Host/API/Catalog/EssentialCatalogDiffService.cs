using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.ReferenceData;
using Entitlements.Domain.Enums;
using Entitlements.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace API.Catalog;

/// <summary>
/// Compares the discovered code-defined <see cref="CatalogSnapshot"/> against the persisted
/// Identity and Entitlements databases across permissions, system roles, features, editions,
/// workspaces, menu items, and SCRIPE internal health.
/// </summary>
public sealed partial class EssentialCatalogDiffService
{
    private readonly EssentialCatalogDiscoveryService _discovery;
    private readonly IdentityDbContext _identityDb;
    private readonly EntitlementsDbContext _entitlementsDb;
    private readonly IHostEnvironment _environment;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly ICurrentUser? _currentUser;

    public EssentialCatalogDiffService(
        EssentialCatalogDiscoveryService discovery,
        IdentityDbContext identityDb,
        EntitlementsDbContext entitlementsDb,
        IHostEnvironment environment,
        IRlsElevationScope? rlsElevation = null,
        ICurrentUser? currentUser = null
    )
    {
        _discovery = discovery;
        _identityDb = identityDb;
        _entitlementsDb = entitlementsDb;
        _environment = environment;
        _rlsElevation = rlsElevation;
        _currentUser = currentUser;
    }

    /// <summary>Computes a complete non-destructive diff between code providers and database state.</summary>
    public async Task<CatalogDiffReport> ComputeDiffAsync(CancellationToken ct = default)
    {
        using var rlsScope = BeginCatalogDiffScope();
        var snapshot = _discovery.Discover();

        var permDiff = await DiffPermissionsAsync(snapshot.Permissions, ct);
        var featureDiff = await DiffFeaturesAsync(snapshot.Features, ct);
        var (editionDiff, editionFeatureDiff) = await DiffEditionsAndValuesAsync(
            snapshot.Editions,
            ct
        );
        var workspaceDiff = await DiffWorkspacesAsync(snapshot.Workspaces, ct);
        var menuDiff = await DiffMenuItemsAsync(snapshot.MenuItems, ct);
        var (roleDiff, scripeHealth) = await DiffSystemRolesAndInternalAsync(
            snapshot.Permissions,
            ct
        );

        var domains = new List<CatalogDomainDiff>
        {
            permDiff,
            roleDiff,
            featureDiff,
            editionDiff,
            editionFeatureDiff,
            workspaceDiff,
            menuDiff,
        };

        var totalChanges = domains.Sum(d => d.TotalChanges) + scripeHealth.Issues.Count;
        return new CatalogDiffReport(
            DateTime.UtcNow,
            _environment.EnvironmentName,
            HasDrift: totalChanges > 0,
            TotalChanges: totalChanges,
            Domains: domains,
            ScripeInternalHealth: scripeHealth
        );
    }

    private async Task<CatalogDomainDiff> DiffPermissionsAsync(
        IReadOnlyList<CatalogPermissionItem> codePerms,
        CancellationToken ct
    )
    {
        var dbPerms = await _identityDb
            .Permissions.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var dbByKey = new Dictionary<string, Permission>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in dbPerms)
        {
            dbByKey.TryAdd($"{p.Resource}.{p.Action}", p);
        }

        var missing = new List<CatalogDriftEntry>();
        var modified = new List<CatalogDriftEntry>();
        var renamed = new List<CatalogDriftEntry>();

        foreach (var item in codePerms)
        {
            if (dbByKey.TryGetValue(item.Code, out var existing))
            {
                var changes = DescribePermissionDiff(existing, item);
                if (changes.Count > 0)
                {
                    modified.Add(
                        new CatalogDriftEntry(item.Code, "modified", string.Join(", ", changes))
                    );
                }
                continue;
            }

            var oldMatch = item.RenamedFrom.FirstOrDefault(oldKey =>
                dbByKey.TryGetValue(oldKey, out var oldPerm) && oldPerm.IsSystem
            );
            if (oldMatch is not null)
            {
                renamed.Add(
                    new CatalogDriftEntry(
                        item.Code,
                        "renamed",
                        $"Migrates legacy '{oldMatch}' -> '{item.Code}'",
                        oldMatch
                    )
                );
            }
            else
            {
                missing.Add(
                    new CatalogDriftEntry(
                        item.Code,
                        "missing",
                        $"Module={item.RequiredModule}, PlatformOnly={item.PlatformOnly}"
                    )
                );
            }
        }

        var activeCodes = codePerms.Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var renameSources = codePerms
            .SelectMany(p => p.RenamedFrom)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var orphaned = dbPerms
            .Where(p =>
                p.IsSystem
                && !p.IsDeleted
                && !activeCodes.Contains($"{p.Resource}.{p.Action}")
                && !renameSources.Contains($"{p.Resource}.{p.Action}")
            )
            .Select(p => new CatalogDriftEntry(
                $"{p.Resource}.{p.Action}",
                "orphaned",
                $"System permission absent from providers (Module={p.RequiredModule ?? "unknown"})"
            ))
            .ToList();

        return new CatalogDomainDiff(
            "permissions",
            codePerms.Count,
            dbPerms.Count(p => p.IsActive && !p.IsDeleted),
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

    private async Task<CatalogDomainDiff> DiffFeaturesAsync(
        IReadOnlyList<CatalogFeatureItem> codeFeatures,
        CancellationToken ct
    )
    {
        var dbFeatures = await _entitlementsDb
            .Features.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        var dbByKey = new Dictionary<string, Entitlements.Domain.Entities.Feature>(
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var f in dbFeatures)
        {
            dbByKey.TryAdd(f.Name, f);
        }

        var missing = new List<CatalogDriftEntry>();
        var modified = new List<CatalogDriftEntry>();
        var renamed = new List<CatalogDriftEntry>();

        foreach (var item in codeFeatures)
        {
            if (dbByKey.TryGetValue(item.Key, out var existing))
            {
                var diffs = new List<string>();
                if (!existing.IsActive || existing.IsDeleted)
                    diffs.Add("inactive/deleted");
                if (existing.DefaultValue != item.DefaultValue)
                    diffs.Add($"DefaultValue:{existing.DefaultValue}->{item.DefaultValue}");
                if (existing.IsVisibleInUI != item.IsVisibleInUi)
                    diffs.Add("IsVisibleInUI");
                if (existing.SortOrder != item.SortOrder)
                    diffs.Add("SortOrder");
                if (existing.DisplayNameEn != item.NameEn || existing.DisplayNameAr != item.NameAr)
                    diffs.Add("DisplayName");
                if (diffs.Count > 0)
                    modified.Add(
                        new CatalogDriftEntry(item.Key, "modified", string.Join(", ", diffs))
                    );
                continue;
            }

            var oldMatch = item.RenamedFrom.FirstOrDefault(oldKey =>
                dbByKey.TryGetValue(oldKey, out var oldF) && oldF.IsSystem
            );
            if (oldMatch is not null)
                renamed.Add(
                    new CatalogDriftEntry(
                        item.Key,
                        "renamed",
                        $"Migrates '{oldMatch}' -> '{item.Key}'",
                        oldMatch
                    )
                );
            else
                missing.Add(
                    new CatalogDriftEntry(
                        item.Key,
                        "missing",
                        $"Type={item.ValueType}, Default={item.DefaultValue}"
                    )
                );
        }

        var activeKeys = codeFeatures
            .Select(f => f.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var renameSources = codeFeatures
            .SelectMany(f => f.RenamedFrom)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphaned = dbFeatures
            .Where(f =>
                f.IsSystem
                && !f.IsDeleted
                && !activeKeys.Contains(f.Name)
                && !renameSources.Contains(f.Name)
            )
            .Select(f => new CatalogDriftEntry(
                f.Name,
                "orphaned",
                $"System feature absent from providers (Module={f.Module})"
            ))
            .ToList();

        return new CatalogDomainDiff(
            "features",
            codeFeatures.Count,
            dbFeatures.Count(f => f.IsActive && !f.IsDeleted),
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

    private async Task<(
        CatalogDomainDiff Editions,
        CatalogDomainDiff EditionFeatures
    )> DiffEditionsAndValuesAsync(
        IReadOnlyList<CatalogEditionItem> codeEditions,
        CancellationToken ct
    )
    {
        var dbEditions = await _entitlementsDb
            .Editions.IgnoreQueryFilters()
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .AsNoTracking()
            .Where(e => e.IsSystem && !e.IsDeleted)
            .ToListAsync(ct);

        var dbByName = dbEditions.ToDictionary(e => e.Name, StringComparer.OrdinalIgnoreCase);
        var edMissing = new List<CatalogDriftEntry>();
        var edModified = new List<CatalogDriftEntry>();
        var efMissing = new List<CatalogDriftEntry>();
        var efModified = new List<CatalogDriftEntry>();
        var efOrphaned = new List<CatalogDriftEntry>();
        var totalExpectedMatrix = codeEditions.Sum(e => e.FeatureValues.Count);
        var totalActiveDbMatrix = 0;

        foreach (var ed in codeEditions)
        {
            if (!dbByName.TryGetValue(ed.Name, out var dbEd))
            {
                edMissing.Add(
                    new CatalogDriftEntry(
                        ed.Name,
                        "missing",
                        $"System edition ({ed.Scope}, Tier={ed.TierLevel})"
                    )
                );
                foreach (var kv in ed.FeatureValues)
                {
                    efMissing.Add(
                        new CatalogDriftEntry(
                            $"{ed.Name}:{kv.Key}",
                            "missing",
                            $"Expected={kv.Value}"
                        )
                    );
                }
                continue;
            }

            if (
                dbEd.DisplayNameEn != ed.DisplayNameEn
                || dbEd.DisplayNameAr != ed.DisplayNameAr
                || dbEd.TierLevel != ed.TierLevel
            )
            {
                edModified.Add(
                    new CatalogDriftEntry(
                        ed.Name,
                        "modified",
                        "Edition display name or tier differs"
                    )
                );
            }

            var activeDbFeatures = dbEd
                .Features.Where(ef => !ef.IsDeleted && ef.Feature != null)
                .ToList();
            totalActiveDbMatrix += activeDbFeatures.Count;
            var efByKey = activeDbFeatures.ToDictionary(
                ef => ef.Feature.Name,
                StringComparer.OrdinalIgnoreCase
            );

            foreach (var (featKey, expectedVal) in ed.FeatureValues)
            {
                if (!efByKey.TryGetValue(featKey, out var actualEf))
                {
                    efMissing.Add(
                        new CatalogDriftEntry(
                            $"{ed.Name}:{featKey}",
                            "missing",
                            $"Expected={expectedVal}"
                        )
                    );
                }
                else if (!string.Equals(actualEf.Value, expectedVal, StringComparison.Ordinal))
                {
                    efModified.Add(
                        new CatalogDriftEntry(
                            $"{ed.Name}:{featKey}",
                            "modified",
                            $"DB='{actualEf.Value}' -> Code='{expectedVal}'"
                        )
                    );
                }
            }

            foreach (var actualEf in activeDbFeatures)
            {
                if (!ed.FeatureValues.ContainsKey(actualEf.Feature.Name))
                {
                    efOrphaned.Add(
                        new CatalogDriftEntry(
                            $"{ed.Name}:{actualEf.Feature.Name}",
                            "orphaned",
                            $"Orphaned value '{actualEf.Value}'"
                        )
                    );
                }
            }
        }

        var edDiff = new CatalogDomainDiff(
            "editions",
            codeEditions.Count,
            dbEditions.Count,
            edMissing.Count,
            edModified.Count,
            0,
            0,
            edMissing,
            edModified,
            [],
            []
        );
        var efDiff = new CatalogDomainDiff(
            "edition_features",
            totalExpectedMatrix,
            totalActiveDbMatrix,
            efMissing.Count,
            efModified.Count,
            0,
            efOrphaned.Count,
            efMissing,
            efModified,
            [],
            efOrphaned
        );
        return (edDiff, efDiff);
    }
}
