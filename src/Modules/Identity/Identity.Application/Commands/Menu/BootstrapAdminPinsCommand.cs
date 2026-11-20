using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Ensures the current admin has at least one workspace pinned (bootstrap).
///
/// Called by the NavigationProvider immediately after login (before workspace stubs are fetched).
/// If the admin already has pins, this is a no-op.
/// If no pins exist, auto-pins the admin's first Admin-type workspace (SortOrder = 0).
///
/// This command exists to keep the auto-pin bootstrap out of the GetAuthorizedWorkspacesQueryHandler
/// (Queries must be side-effect-free — CQRS principle).
/// </summary>
public sealed record BootstrapAdminPinsCommand
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when admin workspace pins are bootstrapped.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Workspaces:", "AuthorizedNavigation:", "MenuItems:"];
}
