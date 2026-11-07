using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey authentication — generates a challenge and returns
/// PublicKeyCredentialRequestOptions for navigator.credentials.get().
/// No auth required (this IS the login endpoint).
/// </summary>
public sealed record BeginPasskeyAuthenticationCommand(
    /// <summary>Optional: email/username for non-discoverable flow</summary>
    string? Identifier,
    /// <summary>Optional: tenant-scoped login</summary>
    string? TenantId
) : ICommand<PasskeyAuthenticationOptions>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
