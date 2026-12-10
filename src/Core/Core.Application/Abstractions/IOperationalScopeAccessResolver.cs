namespace Core.Application.Abstractions;

/// <summary>
/// Represents the OperationalScopeTarget type.
/// </summary>
public sealed record OperationalScopeTarget(Guid SiteId, Guid FacilityId, Guid ResourceId);

/// <summary>
/// Represents the IOperationalScopeAccessResolver type.
/// </summary>
public interface IOperationalScopeAccessResolver
{
    Task<bool> CanAccessAsync(
        Guid tenantId,
        OperationalScopeTarget target,
        CancellationToken ct = default
    );

    Task<IReadOnlyCollection<Guid>> GetAccessibleResourceIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    );

    Task<IReadOnlyCollection<Guid>> GetAccessibleFacilityIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    );

    Task<IReadOnlyCollection<Guid>> GetAccessibleSiteIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks whether the current actor may access <paramref name="branchId"/> under <paramref name="tenantId"/>
    /// according to branch operational scope grants, home-branch assignment fallback, or an explicit tenant-wide override permission.
    /// </summary>
    Task<bool> CanAccessBranchAsync(
        Guid tenantId,
        Guid branchId,
        string? overridePermission = "branches.scope-override",
        CancellationToken ct = default
    ) => Task.FromResult(false);

    /// <summary>
    /// Filters <paramref name="branchIds"/> to those accessible to the current actor under <paramref name="tenantId"/>.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetAccessibleBranchIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> branchIds,
        string? overridePermission = "branches.scope-override",
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

    /// <summary>
    /// Returns <see langword="true"/> only when the current actor holds explicit tenant-wide scope
    /// for <paramref name="tenantId"/> (never returning true for branch-restricted operators and
    /// never consulting <c>venue.scope.override</c>).
    /// </summary>
    Task<bool> HasTenantWideScopeAsync(
        Guid tenantId,
        string? overridePermission = "branches.scope-override",
        CancellationToken ct = default
    ) => Task.FromResult(false);
}
