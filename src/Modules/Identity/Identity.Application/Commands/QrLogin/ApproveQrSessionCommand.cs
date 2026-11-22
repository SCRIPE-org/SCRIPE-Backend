using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Approve a QR login session from an authenticated device (e.g., mobile phone).
/// Requires valid JWT. Issues new tokens for the initiating device and stores them
/// on the session for the polling endpoint to deliver.
/// </summary>
/// <param name="SessionToken">Session token scanned from QR code.</param>
/// <param name="DeviceInfo">Optional client device metadata.</param>
/// <param name="IpAddress">Optional client IP address.</param>
public sealed record ApproveQrSessionCommand(
    string SessionToken,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<QrApprovalConfirmation>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a QR session is approved.</summary>
    public string[] CachePrefixesToInvalidate => ["QrSession:"];
}
