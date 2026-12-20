using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Atomically enforces Sudo step-up verification before marking an administrator unavailable
/// for operations and revoking all active tokens, SignalR hubs, and Sudo windows.
/// </summary>
/// <param name="AdminId">Authenticated administrator identifier requesting deactivation.</param>
public sealed record DeactivateAccountCommand(Guid AdminId)
    : ICommand,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSudoProtectedCommand,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when an administrator account is deactivated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["AccountContext:", "AccountDossier:", "AccountSessions:"];
}
