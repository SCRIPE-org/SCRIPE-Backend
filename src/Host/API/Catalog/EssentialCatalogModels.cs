namespace API.Catalog;

/// <summary>Complete code-defined baseline catalog snapshot discovered from compiled DI providers.</summary>
public sealed record CatalogSnapshot(
    DateTime GeneratedAtUtc,
    CatalogSummary Summary,
    IReadOnlyList<CatalogPermissionItem> Permissions,
    IReadOnlyList<CatalogFeatureItem> Features,
    IReadOnlyList<CatalogEditionItem> Editions,
    IReadOnlyList<CatalogWorkspaceItem> Workspaces,
    IReadOnlyList<CatalogMenuItem> MenuItems,
    IReadOnlyList<CatalogModuleSeederItem> ModuleSeeders,
    CatalogScripeInternalSpec ScripeInternalSpec
);

/// <summary>High-level item counts across all essential catalog domains.</summary>
public sealed record CatalogSummary(
    int PermissionProviders,
    int Permissions,
    int PlatformOnlyPermissions,
    int TenantEligiblePermissions,
    int ScripeInternalEligiblePermissions,
    int FeatureProviders,
    int Features,
    int Editions,
    int MenuProviders,
    int Workspaces,
    int MenuItems,
    int ModuleSeeders
);

/// <summary>Code-declared permission metadata entry.</summary>
public sealed record CatalogPermissionItem(
    string Code,
    string Resource,
    string Action,
    string NameEn,
    string NameAr,
    string DescriptionEn,
    string DescriptionAr,
    string Category,
    string RequiredModule,
    string? RequiredFeature,
    bool PlatformOnly,
    bool IsGloballyAvailable,
    bool ScripeInternalEligible,
    int DisplayOrder,
    IReadOnlyList<string> DefaultRoles,
    IReadOnlyList<string> RenamedFrom
);

/// <summary>Code-declared feature/quota definition entry.</summary>
public sealed record CatalogFeatureItem(
    string Key,
    string Module,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string ValueType,
    string DefaultValue,
    string? Category,
    int SortOrder,
    bool IsVisibleInUi,
    bool IsMarketingOnly,
    IReadOnlyList<string> RenamedFrom
);

/// <summary>Code-declared system edition and its full feature value matrix.</summary>
public sealed record CatalogEditionItem(
    string Name,
    string DisplayNameEn,
    string DisplayNameAr,
    int TierLevel,
    string Scope,
    IReadOnlyDictionary<string, string> FeatureValues
);

/// <summary>Code-declared canonical workspace entry.</summary>
public sealed record CatalogWorkspaceItem(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    string Type,
    string ContextScope,
    string? FeatureFlag,
    string? HomeRoute,
    string? PlatformHomeRoute,
    string? RequiredPermission,
    IReadOnlyList<string> RenamedFrom
);

/// <summary>Flattened code-declared menu item entry with resolved hierarchy.</summary>
public sealed record CatalogMenuItem(
    string Slug,
    string WorkspaceKey,
    string? ParentSlug,
    string NameEn,
    string NameAr,
    string? Route,
    string? Icon,
    int SortOrder,
    string? Resource,
    string? FeatureFlag,
    bool RequiresPlatformContext,
    bool RequiresTenantContext,
    IReadOnlyList<string> RenamedFrom
);

/// <summary>Registered <c>IModuleSeeder</c> production baseline runner entry.</summary>
public sealed record CatalogModuleSeederItem(string ModuleName, int Order, string TypeName);

/// <summary>Expected structural and security baseline for the sovereign SCRIPE internal tenant.</summary>
public sealed record CatalogScripeInternalSpec(
    string TenantCode,
    string TenantName,
    string EditionName,
    string SuperUserRoleCode,
    string BootstrapOperationalUsername,
    int ExpectedEligiblePermissionCount
);

/// <summary>Individual drift item detected between code catalog and persisted database.</summary>
public sealed record CatalogDriftEntry(
    string Key,
    string Status,
    string Details,
    string? OldKey = null
);

/// <summary>Per-domain diff summary comparing code definitions to live database state.</summary>
public sealed record CatalogDomainDiff(
    string Domain,
    int CodeCount,
    int DbActiveCount,
    int MissingCount,
    int ModifiedCount,
    int RenamedCount,
    int OrphanedCount,
    IReadOnlyList<CatalogDriftEntry> Missing,
    IReadOnlyList<CatalogDriftEntry> Modified,
    IReadOnlyList<CatalogDriftEntry> Renamed,
    IReadOnlyList<CatalogDriftEntry> Orphaned
)
{
    /// <summary>Total pending drift changes in this domain.</summary>
    public int TotalChanges => MissingCount + ModifiedCount + RenamedCount + OrphanedCount;
}

/// <summary>Health evaluation of the SCRIPE internal tenant and system user roles.</summary>
public sealed record CatalogScripeInternalHealth(
    bool TenantExists,
    bool IsInternalKind,
    bool HasInternalEditionName,
    bool HasUnlimitedSettings,
    bool HasSuperUserRole,
    int InternalRolePermissionCount,
    int InternalTenantPermissionCount,
    int ExpectedEligiblePermissionCount,
    bool HasActiveLifetimeInternalSubscription,
    int SystemSuperUserPermissionCount,
    int ExpectedSystemSuperUserPermissionCount,
    IReadOnlyList<string> Issues
);

/// <summary>Full multi-domain diff report produced by <c>--catalog-diff</c>.</summary>
public sealed record CatalogDiffReport(
    DateTime GeneratedAtUtc,
    string Environment,
    bool HasDrift,
    int TotalChanges,
    IReadOnlyList<CatalogDomainDiff> Domains,
    CatalogScripeInternalHealth ScripeInternalHealth
);

/// <summary>Execution report produced by <c>--catalog-sync</c>.</summary>
public sealed record CatalogSyncReport(
    DateTime ExecutedAtUtc,
    string Environment,
    bool Applied,
    bool DryRun,
    bool PrunedOrphans,
    CatalogDiffReport Before,
    CatalogDiffReport After
);
