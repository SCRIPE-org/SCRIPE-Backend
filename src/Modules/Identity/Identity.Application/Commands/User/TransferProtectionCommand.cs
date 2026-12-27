using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.User;

/// <summary>
/// Transfer the IsProtected flag from the current protected user to the target user.
/// The source user loses protection, the target user gains it.
/// </summary>
public sealed record TransferProtectionCommand(string ToUserId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when protected status is transferred.</summary>
    public string[] CachePrefixesToInvalidate => ["User:", "AccountDossier:"];
}
