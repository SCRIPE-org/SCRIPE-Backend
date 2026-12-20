using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Create a new QR login session. Returns a session token to encode in a QR code.
/// No auth required — this is the initiating device (e.g., desktop browser).
/// Session expires in 5 minutes.
/// </summary>
public sealed record CreateQrSessionCommand(string? TenantId, string? IpAddress, string? UserAgent)
    : ICommand<QrSessionCreatedResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a QR session is created.</summary>
    public string[] CachePrefixesToInvalidate => ["QrSession:"];
}
