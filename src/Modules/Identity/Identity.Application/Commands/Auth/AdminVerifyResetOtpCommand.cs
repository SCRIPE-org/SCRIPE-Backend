using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to verify an administrator password reset OTP.
/// </summary>
public sealed record AdminVerifyResetOtpCommand(string Email, string Code, string? Method = null)
    : ICommand<AdminVerifyOtpResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a reset OTP is verified.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
