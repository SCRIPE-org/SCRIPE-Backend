using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Reject a QR login session. Sets status to Rejected.
/// The polling device will see the rejection and display an error.
/// </summary>
public sealed record RejectQrSessionCommand(string SessionToken)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a QR session is rejected.</summary>
    public string[] CachePrefixesToInvalidate => ["QrSession:"];
}
