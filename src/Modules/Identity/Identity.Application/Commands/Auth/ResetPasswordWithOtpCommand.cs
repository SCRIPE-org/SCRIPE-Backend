using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to reset a user password using an OTP.
/// </summary>
public sealed record ResetPasswordWithOtpCommand(
    string Email,
    string Code,
    string NewPassword,
    string? TenantId = null,
    string? TenantCode = null
) : ICommand, IInvalidatesCache, IIdempotentCommand, IPreAuthRlsRequest
{
    /// <summary>Gets or sets the optimistic concurrency token for the user record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a user password is reset.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
