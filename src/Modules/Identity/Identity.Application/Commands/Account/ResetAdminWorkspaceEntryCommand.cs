using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for <c>DELETE /api/v1/account/preferences/workspace-entries/{workspaceKey}</c>.
/// </summary>
/// <param name="WorkspaceKey">Target workspace key whose personal override should be cleared.</param>
public sealed record ResetAdminWorkspaceEntryCommand(string WorkspaceKey)
    : ICommand,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets cache prefixes invalidated (personal nav stamp is bumped per-user inside handler).</summary>
    public string[] CachePrefixesToInvalidate => [];
}
