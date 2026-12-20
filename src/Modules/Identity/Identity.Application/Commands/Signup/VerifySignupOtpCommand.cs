using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Verify the signup email OTP code.
/// On success, returns a signed verification token (15-min TTL) proving email ownership.
/// On failure, increments attempt counter (max 5 attempts).
/// </summary>
public sealed record VerifySignupOtpCommand(string Email, string Code)
    : ICommand<SignupOtpVerificationResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a signup OTP is verified.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupOtp:"];
}
