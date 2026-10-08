using Core.Application.Common;
using AstraFlow.Mediator;

namespace Identity.Application.Queries.Public;

/// <summary>
/// Get safe, aggregate platform-wide stats for the public marketing site.
/// No tenant context, no auth â€” must never include per-tenant or financial data.
/// </summary>
public sealed record GetPublicPlatformStatsQuery() : IQuery<Result<PublicPlatformStatsResponse>>;

/// <summary>Public-safe platform stats â€” counts only, no revenue or per-tenant data.</summary>
/// <summary>
/// Represents the PublicPlatformStatsResponse type.
/// </summary>
public sealed record PublicPlatformStatsResponse(
    int ActiveTenants,
    int ActiveModules,
    string UptimeSla
);
