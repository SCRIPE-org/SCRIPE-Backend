namespace Core.Application.Abstractions;

/// <summary>
/// Coordinates supplied by the module that owns the hierarchy. They are scalar facts only;
/// the resolver never reads Facility Operations or Resource Scheduling persistence directly.
/// </summary>
/// <param name="ResourceId">
/// The Facility Operations resource-profile identity. RSB derives this from its own schedulable
/// resource; it never treats its scheduling-row ID as the operational hierarchy authority.
/// </param>
public sealed record OperationalScopeTarget(Guid SiteId, Guid FacilityId, Guid ResourceId);

/// <summary>
/// Resolves an authenticated admin's access to an operational target after the caller has
/// established its tenant and supplied authoritative hierarchy coordinates.
/// Implemented by Identity because grants, tenant policy and protected-owner authority belong
/// there; consumed through this Core contract by operational modules.
/// </summary>
public interface IOperationalScopeAccessResolver
{
    Task<bool> CanAccessAsync(
        Guid tenantId,
        OperationalScopeTarget target,
        CancellationToken ct = default);

    /// <summary>
    /// Set-based counterpart to <see cref="CanAccessAsync"/> for paged operational read models.
    /// Implementations must preserve the same tenant-wide, restricted, grant, owner and audited
    /// override policy while allowing callers to filter before counting and paging.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetAccessibleResourceIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<OperationalScopeTarget> targets,
        CancellationToken ct = default);
}
