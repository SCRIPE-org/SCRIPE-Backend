namespace Identity.Application.Queries.Public;

/// <summary>Public-safe platform stats — counts only, no revenue or per-tenant data.</summary>
public sealed record PublicPlatformStatsResponse(
    int ActiveTenants,
    int ActiveModules,
    string UptimeSla
);
