using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Create a new QR login session. Returns a session token to encode in a QR code.
/// No auth required — this is the initiating device (e.g., desktop browser).
/// Session expires in 5 minutes.
/// </summary>
public sealed record CreateQrSessionCommand(string? TenantId, string? IpAddress, string? UserAgent)
    : ICommand<QrSessionCreatedResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Poll the status of a QR login session.
/// Called by the initiating device every 2 seconds.
/// When status = "approved", returns the JWT tokens (single-use delivery).
/// </summary>
public sealed record CheckQrSessionStatusQuery(string SessionId)
    : ICommand<QrSessionStatusResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Approve a QR login session from an authenticated device (e.g., mobile phone).
/// Requires valid JWT. Issues new tokens for the initiating device and stores them
/// on the session for the polling endpoint to deliver.
/// </summary>
public sealed record ApproveQrSessionCommand(
    /// <summary>Session token scanned from QR code</summary>
    string SessionToken,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<QrApprovalConfirmation>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Reject a QR login session. Sets status to Rejected.
/// The polling device will see the rejection and display an error.
/// </summary>
public sealed record RejectQrSessionCommand(string SessionToken) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
