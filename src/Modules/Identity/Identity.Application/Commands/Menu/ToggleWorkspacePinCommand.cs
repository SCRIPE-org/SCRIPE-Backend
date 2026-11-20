using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Toggles a workspace pin for the current admin.
///
/// If the workspace is not pinned → creates a pin.
/// If the workspace is already pinned → removes the pin.
///
/// Returns <see cref="TogglePinResponse"/> with:
///   - IsPinned: true if the workspace is now pinned, false if it was unpinned.
///   - PinSortOrder: the backend-assigned sort order (null when unpinned).
///     Always use this value — never compute sort order client-side.
/// </summary>
public sealed record ToggleWorkspacePinCommand(string WorkspaceKey)
    : ICommand<TogglePinResponse>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the optimistic concurrency token for the pin operation.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a workspace pin is toggled.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Workspaces:", "AuthorizedNavigation:", "MenuItems:"];
}
