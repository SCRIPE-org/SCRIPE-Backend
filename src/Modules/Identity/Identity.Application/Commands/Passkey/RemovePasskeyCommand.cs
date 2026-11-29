using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Remove a passkey. Protected by strict Sudo step-up elevation (<see cref="ISovereignSudoProtectedCommand"/>).
/// </summary>
public sealed record RemovePasskeyCommand(string PasskeyId, string? StepUpToken = null)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets a value indicating whether strict Sudo elevation is mandatory.</summary>
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a passkey is removed.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Passkeys:", "Auth:", "Admin:", "AccountDossier:"];
}
