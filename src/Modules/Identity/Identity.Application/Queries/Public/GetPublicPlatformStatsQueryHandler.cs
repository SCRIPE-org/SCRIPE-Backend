using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Public;

/// <summary>
/// Handler for GetPublicPlatformStatsQuery — real, safe aggregate counts only.
/// ActiveModules and UptimeSla describe this deployment's real capabilities/commitment
/// and are not backed by a database table (modules are a deployment-time fact, not
/// row data), so they are stated as constants rather than queried.
/// </summary>
public sealed class GetPublicPlatformStatsQueryHandler
    : IRequestHandler<GetPublicPlatformStatsQuery, Result<PublicPlatformStatsResponse>>
{
    private readonly ITenantRepository _tenantRepository;

    /// <summary>Count of top-level product modules deployed in this SCRIPE instance.</summary>
    private const int ActiveModules = 14;

    /// <summary>Documented SLA commitment — matches the marketing site's own trust strip.</summary>
    private const string UptimeSla = "99.9%";

    public GetPublicPlatformStatsQueryHandler(ITenantRepository tenantRepository)
    {
        _tenantRepository = tenantRepository;
    }

    public async Task<Result<PublicPlatformStatsResponse>> Handle(
        GetPublicPlatformStatsQuery request,
        CancellationToken ct
    )
    {
        var activeTenants = await _tenantRepository.CountAsync(null, ct);

        return new PublicPlatformStatsResponse(
            ActiveTenants: activeTenants,
            ActiveModules: ActiveModules,
            UptimeSla: UptimeSla
        );
    }
}
