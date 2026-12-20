using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for DELETE /api/v1/account/integrations/{itemType}/{itemId}.
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
/// <param name="ItemType">Integration item category (<c>PAT</c> or <c>SSO</c>).</param>
/// <param name="EncryptedItemId">Encrypted identifier of the integration item to revoke or unlink.</param>
public sealed record DeleteAccountIntegrationItemCommand(string ItemType, string EncryptedItemId)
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

    /// <summary>Gets the cache key prefixes invalidated when an account integration item is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountIntegrations:", "AccountContext:"];
}
