using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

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
) : ICommand<Guid>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a workspace is created.</summary>
    public string[] CachePrefixesToInvalidate => ["Workspaces:", "AuthorizedNavigation:"];
}
