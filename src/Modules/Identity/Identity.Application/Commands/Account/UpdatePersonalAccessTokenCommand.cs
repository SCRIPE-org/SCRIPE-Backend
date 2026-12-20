using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for <c>PUT /api/v1/account/integrations/pats/{id}</c>.
/// Updates a Personal Access Token's metadata, granted scopes, CIDR perimeter, or expiration
/// under Sudo elevation without rotating the secret hash.
/// </summary>
/// <param name="EncryptedPatId">Encrypted identifier of the Personal Access Token.</param>
/// <param name="Payload">Updated token configuration payload.</param>
public sealed record UpdatePersonalAccessTokenCommand(
    string EncryptedPatId,
    UpdatePersonalAccessTokenRequest Payload
)
    : ICommand<AccountPersonalAccessTokenDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSudoProtectedCommand,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the Personal Access Token record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when a PAT configuration is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountIntegrations:", "AccountContext:"];
}
