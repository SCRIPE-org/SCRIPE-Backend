using AstraFlow.Mediator;
using Core.Application.Common;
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

    /// <summary>
    /// Initializes a new instance of <see cref="GetPublicPlatformStatsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    public GetPublicPlatformStatsQueryHandler(ITenantRepository tenantRepository)
    {
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="GetPublicPlatformStatsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PublicPlatformStatsResponse>> Handle(
        GetPublicPlatformStatsQuery request,
        CancellationToken ct
    )
    {
        var activeTenants = await _tenantRepository.CountCustomerTenantsAsync(
            accessibleTenantIds: null,
            activeOnly: true,
            ct: ct
        );

        return new PublicPlatformStatsResponse(
            ActiveTenants: activeTenants,
            ActiveModules: ActiveModules,
            UptimeSla: UptimeSla
        );
    }
}
