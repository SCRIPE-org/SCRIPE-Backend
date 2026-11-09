using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey registration — generates a challenge and returns
/// PublicKeyCredentialCreationOptions for navigator.credentials.create().
/// Requires authenticated admin (existing JWT).
/// </summary>
public sealed record BeginPasskeyRegistrationCommand(string? DeviceName = null)
    : ICommand<PasskeyRegistrationOptions>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
