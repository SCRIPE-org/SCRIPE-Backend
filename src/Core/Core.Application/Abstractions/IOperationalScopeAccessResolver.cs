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
}
