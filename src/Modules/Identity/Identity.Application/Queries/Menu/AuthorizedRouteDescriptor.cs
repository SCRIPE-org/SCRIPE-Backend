namespace Identity.Application.Queries.Menu;

/// <summary>
/// Context-aware authorization state descriptor for a canonical application route.
/// </summary>
public sealed record AuthorizedRouteDescriptor(
    string Route,
    string AccessState,
    string? WorkspaceKey,
    string? RequiredFeature,
    bool RequiresTenantContext
);
