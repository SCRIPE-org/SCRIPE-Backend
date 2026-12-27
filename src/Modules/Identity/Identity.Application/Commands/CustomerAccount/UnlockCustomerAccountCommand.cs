using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Command payload record used to unlock a locked-out customer account with Sudo verification
/// and mandatory security auditing.
/// </summary>
public sealed record UnlockCustomerAccountCommand(string Id, string? Reason = null)
    : ICommand,
        IRequireFeature,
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

    /// <summary>Gets the cache key prefixes invalidated when a customer account is unlocked.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:", "Auth:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.CustomerAccounts.Unlock.Enabled";
}
