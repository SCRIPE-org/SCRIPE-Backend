using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Complete passkey registration — verifies the attestation response
/// and stores the credential (public key + metadata).
/// </summary>
public sealed record CompletePasskeyRegistrationCommand(
    string AttestationObjectBase64,
    string ClientDataJsonBase64,
    string DeviceName,
    IReadOnlyList<string>? Transports = null,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    string? AttestationMode = null,
    string? CredentialIdBase64 = null,
    string? StepUpToken = null
)
    : ICommand<PasskeyRegistrationResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a passkey is registered.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Passkeys:", "Auth:", "Admin:", "AccountDossier:"];
}
