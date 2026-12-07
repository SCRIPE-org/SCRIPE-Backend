using Identity.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for requesting an administrator password reset.
/// </summary>
public sealed record AdminRequestPasswordResetCommand(
    string Email,
    string? TenantId = null,
    string Method = "otp"
) : ICommand<OtpSendResponse>, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an admin password reset is requested.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
