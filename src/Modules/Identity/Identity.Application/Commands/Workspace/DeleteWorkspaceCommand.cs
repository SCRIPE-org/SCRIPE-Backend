using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Workspace;

/// <summary>Soft-deletes a custom workspace. System workspaces (IsSystem=true) cannot be deleted.</summary>
public sealed record DeleteWorkspaceCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a workspace is deleted.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Workspaces:", "AuthorizedNavigation:", "MenuItems:"];
}
