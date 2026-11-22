using AstraFlow.Mediator;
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
/// (Queries must be side-effect-free — CQRS principle). Cache prefixes are invalidated conditionally
/// in the handler only when a pin row is persisted.
/// </summary>
public sealed record BootstrapAdminPinsCommand : ICommand<bool>, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
