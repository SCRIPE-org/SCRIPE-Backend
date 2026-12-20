using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/integrations (Creates a SHA-256 Personal Access Token).
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
/// <param name="Payload">Integration item creation payload.</param>
public sealed record CreateAccountIntegrationItemCommand(
    CreateAccountIntegrationItemRequest Payload
)
    : ICommand<CreatedAccountIntegrationItemResultDto>,
        IIdempotentCommand,
        IContainsSecretsInResponse,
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

    /// <summary>Gets the cache key prefixes invalidated when an account integration item is created.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountIntegrations:", "AccountContext:"];
}
