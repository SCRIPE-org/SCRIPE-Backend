using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey registration — generates a challenge and returns
/// PublicKeyCredentialCreationOptions for navigator.credentials.create().
/// Requires authenticated admin (existing JWT).
/// </summary>
public sealed record BeginPasskeyRegistrationCommand(
    string? DeviceName = null,
    string? Mode = null,
    string? StepUpToken = null
)
    : ICommand<PasskeyRegistrationOptions>,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when passkey registration begins.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Auth:"];
}
