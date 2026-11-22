using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal RSB-owned resource fact that a commercial caller may consume without reading the RSB
/// DbContext. The facility profile id is an opaque FacilityOperations reference; no aggregate or
/// persistence model crosses the module boundary.
/// </summary>
public sealed record SchedulableResourceSummary(
    Guid SchedulableResourceId,
    Guid TenantId,
    Guid FacilityResourceProfileId,
    bool IsPublished
);

/// <summary>
/// Tenant-scoped cross-module read contract for a bookable resource. Missing and foreign ids use
/// the same NotFound result so callers cannot enumerate RSB data.
/// </summary>
public interface ISchedulableResourceReader
{
    Task<Result<SchedulableResourceSummary>> GetByIdAsync(
        Guid tenantId,
        Guid schedulableResourceId,
        CancellationToken ct = default
    );
}
