using Core.Application.Abstractions;
using Core.Application.Idempotency;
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
    string? Transports,
    object? ClientExtensionResults = null
) : ICommand<PasskeyRegistrationResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
