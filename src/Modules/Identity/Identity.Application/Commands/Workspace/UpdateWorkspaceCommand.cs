using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Workspace;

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
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the workspace record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when a workspace is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}
