using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Workspace;

/// <summary>Creates a new custom workspace (SuperAdmin only). Invalidates menu cache.</summary>
/// <summary>
/// Represents the CreateWorkspaceCommand type.
/// </summary>
public sealed record CreateWorkspaceCommand(
    string Key,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    int? ColorHue,
    double? ColorChroma
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}

/// <summary>Updates an existing workspace. System workspaces can be renamed/reordered but not deleted.</summary>
/// <summary>
/// Represents the UpdateWorkspaceCommand type.
/// </summary>
public sealed record UpdateWorkspaceCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string? Icon,
    int SortOrder,
    bool IsEnabled,
    int? ColorHue,
    double? ColorChroma
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}

/// <summary>Soft-deletes a custom workspace. System workspaces (IsSystem=true) cannot be deleted.</summary>
/// <summary>
/// Represents the DeleteWorkspaceCommand type.
/// </summary>
public sealed record DeleteWorkspaceCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:", "MenuItems:"];
}

/// <summary>Bulk reorder workspaces (drag-drop in primary rail management).</summary>
/// <summary>
/// Represents the ReorderWorkspacesCommand type.
/// </summary>
public sealed record ReorderWorkspacesCommand(IReadOnlyList<(Guid Id, int SortOrder)> Items)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}
