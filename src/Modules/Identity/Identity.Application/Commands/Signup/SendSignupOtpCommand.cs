using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Send a 6-digit OTP to the provided email for signup verification.
/// Always returns success (enumeration-safe — never reveals if email exists).
/// Rate-limited: 3 per 15 minutes per email.
/// </summary>
public sealed record SendSignupOtpCommand(string Email)
    : ICommand<OtpSendResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a signup OTP is issued.</summary>
    public string[] CachePrefixesToInvalidate => ["SignupOtp:"];
}
