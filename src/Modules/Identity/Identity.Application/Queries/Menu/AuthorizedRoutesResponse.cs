namespace Identity.Application.Queries.Menu;

/// <summary>Response: accessible routes and complete route authorization descriptors.</summary>
/// <param name="Routes">Deduplicated, sorted list of routes where AccessState == "authorized".</param>
/// <param name="WorkspaceRouteMap">
/// Authorized routes grouped by workspace key — lets the frontend pre-seed per-workspace
/// route sets without a full JIT fetch for access checking.
/// </param>
/// <param name="RouteDescriptors">
/// Complete authorization descriptors for every non-PBAC-denied route (authorized,
/// tenant_context_required, platform_context_required, feature_disabled).
/// </param>
public sealed record AuthorizedRoutesResponse(
    IReadOnlyList<string> Routes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> WorkspaceRouteMap,
    IReadOnlyList<AuthorizedRouteDescriptor> RouteDescriptors
);
