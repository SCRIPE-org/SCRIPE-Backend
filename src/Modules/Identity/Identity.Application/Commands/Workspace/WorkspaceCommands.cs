using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Workspace;

/// <summary>Creates a new custom workspace (SuperAdmin only). Invalidates menu cache.</summary>
public sealed record CreateWorkspaceCommand(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    int? ColorHue,
    double? ColorChroma
) : IRequest<Result<Guid>>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "MyMenu:"];
}

/// <summary>Updates an existing workspace. System workspaces can be renamed/reordered but not deleted.</summary>
public sealed record UpdateWorkspaceCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    bool IsEnabled,
    int? ColorHue,
    double? ColorChroma
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "MyMenu:"];
}

/// <summary>Soft-deletes a custom workspace. System workspaces (IsSystem=true) cannot be deleted.</summary>
public sealed record DeleteWorkspaceCommand(Guid Id) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "MyMenu:", "MenuItems:"];
}

/// <summary>Bulk reorder workspaces (drag-drop in primary rail management).</summary>
public sealed record ReorderWorkspacesCommand(
    IReadOnlyList<(Guid Id, int SortOrder)> Items
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "MyMenu:"];
}
