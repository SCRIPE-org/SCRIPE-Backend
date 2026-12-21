using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to verify a user's phone number with an OTP code.
/// </summary>
public sealed record VerifyPhoneCommand(
    string PhoneNumber,
    string Code,
    string? TenantId = null,
    string? TenantCode = null
) : ICommand, IInvalidatesCache, IIdempotentCommand, IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a phone number is verified.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
