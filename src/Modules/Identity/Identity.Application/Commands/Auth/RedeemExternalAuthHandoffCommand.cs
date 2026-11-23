using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Atomically consumes a single-use <c>ExternalAuthHandoffTicket</c> via SHA-256 cache claim
/// and constant-time state verification (<c>GAP-04</c>).
/// </summary>
/// <param name="Code">Raw single-use handoff code.</param>
/// <param name="State">Bound CSPRNG handoff state verified in constant time.</param>
public sealed record RedeemExternalAuthHandoffCommand(string Code, string State)
    : ICommand<ExternalAuthHandoffResultDto>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request (single-use ticket never replays).</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public bool IsResponseCacheable => false;

    /// <summary>Gets the cache prefixes invalidated upon redemption.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
