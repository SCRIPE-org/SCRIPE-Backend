using Identity.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to send an email verification OTP.
/// </summary>
public sealed record SendEmailVerificationCommand(
    string Email,
    string? TenantId = null,
    string? TenantCode = null
) : ICommand<OtpSendResponse>, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when email verification is requested.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
