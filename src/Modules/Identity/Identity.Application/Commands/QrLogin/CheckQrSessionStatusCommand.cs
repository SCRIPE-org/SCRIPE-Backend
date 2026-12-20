using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Poll the status of a QR login session and consume approved tokens on single-use delivery.
/// Called by the initiating device every 2 seconds.
/// When status = "approved", returns the JWT tokens (single-use delivery).
/// </summary>
[NaturallyIdempotent(
    "Single-use atomic QR login status check and token consumption polling command"
)]
public sealed record CheckQrSessionStatusCommand(string SessionId)
    : ICommand<QrSessionStatusResponse>,
        IInvalidatesCache,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the cache key prefixes invalidated when a QR session transitions state.</summary>
    public string[] CachePrefixesToInvalidate => ["QrSession:"];
}
