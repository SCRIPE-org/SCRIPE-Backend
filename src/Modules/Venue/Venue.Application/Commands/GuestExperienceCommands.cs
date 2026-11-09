using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Application.Services;

namespace Venue.Application.Commands;

/// <summary>
/// Exchanges an unauthenticated fragment bearer token (from POST body) for an authenticated guest session.
/// </summary>
public sealed record ExchangeGuestSessionCommand(string Token)
    : ICommand<ExchangeGuestSessionResponse>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Cancels a reservation from the guest channel using a validated guest session.
/// </summary>
public sealed record CancelGuestReservationCommand(
    GuestSessionData Session,
    string? Reason,
    string? IdempotencyKey = null
) : ICommand<CancelGuestReservationResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; set; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string IdempotencyOperationKey => "Venue.GuestCancelReservation";
    public bool HasCustomIdempotencyStore => true;

    public string RequiredFeatureName => "Venue.GuestExperience.Enabled";

    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>
/// Operator command to generate/regenerate a secure guest access link for a reservation.
/// </summary>
public sealed record GenerateGuestAccessCommand(string EncryptedReservationId)
    : ICommand<GenerateGuestAccessResponse>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Operator command to revoke any active guest access link for a reservation.
/// </summary>
public sealed record RevokeGuestAccessCommand(string EncryptedReservationId, string? Reason = null)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Operator command to dispatch a guest reservation link to the customer via email.
/// Non-blocking on failure — does not abort or rollback booking transactions.
/// </summary>
public sealed record SendGuestLinkCommand(
    string EncryptedReservationId,
    string? RecipientEmail = null
) : ICommand<SendGuestLinkResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
