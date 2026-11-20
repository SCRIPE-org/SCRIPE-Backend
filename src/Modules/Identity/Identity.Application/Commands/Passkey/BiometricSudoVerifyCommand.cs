using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Biometric Sudo Mode step-up verification command.
/// Validates biometric passkey assertion for the authenticated admin to issue a 15-minute sudo token.
/// </summary>
public sealed record BiometricSudoVerifyCommand(
    string CredentialIdBase64,
    string AuthenticatorDataBase64,
    string ClientDataJsonBase64,
    string SignatureBase64,
    object? ClientExtensionResults = null,
    string? ChallengeToken = null,
    string? UserHandleBase64 = null
) : ICommand<SudoVerifyResult>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when biometric sudo verification succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Auth:", "Admin:"];
}
