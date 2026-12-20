using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Atomically consume a completed SignupSession and issue JWT credentials.
/// Single-use enforcement: only one successful call per Ref is possible (G16).
/// </summary>
public sealed record ConsumeSignupSessionCommand(
    string SignupRef,
    string? DeviceInfo,
    string? IpAddress
)
    : ICommand<SignupCompleteResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a signup session is consumed.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupSessions:"];
}
