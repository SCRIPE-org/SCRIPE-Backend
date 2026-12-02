using Core.Application.Common;

namespace Identity.Application.Queries.Auth;

/// <summary>Result of workspace discovery for a given email.</summary>
public sealed record DiscoverWorkspacesResponse(
    IReadOnlyList<WorkspaceInfo> Workspaces,
    bool HasPlatformAccess
);
