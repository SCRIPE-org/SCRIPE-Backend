using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped Site fact needed by other modules. Never OrganizationCore's
/// Site entity — no owning-module type, EF navigation, or repository crosses this
/// boundary.
/// </summary>
public sealed record SiteSummary(
    Guid SiteId,
    Guid TenantId,
    string Name,
    string? TimeZone,
    Guid? BranchId = null
);

/// <summary>
/// Cross-module read access to OrganizationCore's Site aggregate.
///
/// OrganizationCore is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="siteId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe).
/// </summary>
public interface ISiteReader
{
    Task<Result<SiteSummary>> GetByIdAsync(
        Guid tenantId,
        Guid siteId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<Result<SiteSummary>>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> siteIds,
        CancellationToken ct = default
    );
}
