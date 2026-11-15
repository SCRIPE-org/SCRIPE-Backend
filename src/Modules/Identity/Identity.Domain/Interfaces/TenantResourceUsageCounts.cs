namespace Identity.Domain.Interfaces;

/// <summary>
/// Aggregate resource usage counters for the current tenant/platform.
/// </summary>
public sealed record TenantResourceUsageCounts(
    int ActiveAdminsCount,
    int ActiveRolesCount,
    int ActiveBranchesCount,
    int ActivePasskeysCount
);
