using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/integrations/pats/{id}/roll.
/// Rotates an active Personal Access Token hash cleanly while preserving scopes and CIDR bindings under Sudo protection.
/// </summary>
public sealed record RollPersonalAccessTokenCommand(string EncryptedPatId)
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

    /// <summary>Gets the cache key prefixes invalidated when a PAT secret is rotated.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountIntegrations:", "AccountContext:"];
}
