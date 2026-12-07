using Identity.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to reset an administrator password using an OTP.
/// </summary>
public sealed record AdminResetPasswordWithOtpCommand(
    string Email,
    string Code,
    string NewPassword,
    string[]? TenantIds = null,
    string? Method = null,
    string? ResetGrantToken = null
) : ICommand, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator password is reset.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];
}
