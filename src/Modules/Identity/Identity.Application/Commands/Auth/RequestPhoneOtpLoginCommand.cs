using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Request a phone OTP for login.
/// Resolves the admin by identifier and sends a 6-digit code to their registered phone.
/// Always returns success (enumeration-safe — never reveals if phone/account exists).
/// </summary>
/// <param name="Identifier">Email or username to resolve the admin.</param>
/// <param name="TenantId">Optional tenant scope for multi-tenant disambiguation.</param>
public sealed record RequestPhoneOtpLoginCommand(string Identifier, string? TenantId)
    : ICommand<PhoneOtpRequestResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a phone OTP login challenge is issued.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
