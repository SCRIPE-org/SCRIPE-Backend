using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for <c>PUT /api/v1/account/preferences/workspace-entries/{workspaceKey}</c>.
/// </summary>
/// <param name="WorkspaceKey">Target workspace key.</param>
/// <param name="Payload">Personal start-page request payload.</param>
public sealed record SetAdminWorkspaceEntryCommand(
    string WorkspaceKey,
    SetAdminWorkspaceEntryRequest Payload
)
    : ICommand<AdminWorkspaceEntryPreferenceDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optional optimistic concurrency token.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets cache prefixes invalidated (personal nav stamp is bumped per-user inside handler).</summary>
    public string[] CachePrefixesToInvalidate => [];
}
