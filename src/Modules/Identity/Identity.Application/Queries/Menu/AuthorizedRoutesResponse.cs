namespace Identity.Application.Queries.Menu;

/// <summary>Response: flat array of all accessible route paths.</summary>
/// <param name="Routes">Deduplicated, sorted list of accessible href strings.</param>
/// <param name="WorkspaceRouteMap">
/// Routes grouped by workspace key — lets the frontend pre-seed per-workspace
/// route sets without a full JIT fetch for access checking.
/// </param>
public sealed record AuthorizedRoutesResponse(
    IReadOnlyList<string> Routes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> WorkspaceRouteMap
);
