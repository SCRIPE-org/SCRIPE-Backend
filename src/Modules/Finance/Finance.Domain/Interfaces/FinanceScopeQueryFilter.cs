namespace Finance.Domain.Interfaces;

/// <summary>
/// Multi-coordinate operational scope predicate applied to Finance queries, analytics, and
/// consolidated line visibility checks. Empty allow-lists fail closed when
/// <see cref="IsTenantWide"/> is <see langword="false"/>.
/// </summary>
public sealed record FinanceScopeQueryFilter(
    bool IsTenantWide,
    IReadOnlyCollection<Guid> AllowedBranchIds,
    IReadOnlyCollection<Guid> AllowedDepartmentIds,
    IReadOnlyCollection<Guid> AllowedSiteIds,
    IReadOnlyCollection<Guid> AllowedProfileIds,
    IReadOnlyCollection<Guid> AllowedResourceIds,
    Guid? FilterBranchId = null,
    Guid? FilterSiteId = null,
    Guid? FilterDepartmentId = null,
    Guid? FilterProfileId = null
);

/// <summary>
/// Distinct operational scope coordinates discovered in tenant receivables and payments so the
/// application scope guard can batch-resolve caller grants without loading entity graphs.
/// </summary>
public sealed record FinanceScopeCandidates(
    IReadOnlyCollection<Guid> BranchIds,
    IReadOnlyCollection<Guid> DepartmentIds,
    IReadOnlyCollection<Guid> SiteIds,
    IReadOnlyCollection<(Guid ProfileId, Guid ResourceId)> ProfileTargets
);
