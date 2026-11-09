using Core.Application.Abstractions;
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
    object? ClientExtensionResults = null
) : ICommand<SudoVerifyResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
