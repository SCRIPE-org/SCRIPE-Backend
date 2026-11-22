using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Venue.Application.DTOs;

namespace Venue.Application.Commands;

/// <summary>
/// Exchanges an unauthenticated fragment bearer token (from POST body) for an authenticated guest session.
/// </summary>
/// <param name="Token">Raw bearer token extracted from the guest reservation link fragment.</param>
public sealed record ExchangeGuestSessionCommand(string Token)
    : ICommand<ExchangeGuestSessionResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the resolved idempotency key for the session exchange request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => false;

    /// <summary>Gets cache key prefixes invalidated when access telemetry updates.</summary>
    public string[] CachePrefixesToInvalidate => ["GuestAccess:"];
}
