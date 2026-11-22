using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;
using Venue.Application.Services;

namespace Venue.Application.Commands;

/// <summary>
/// Cancels a reservation from the guest channel using a validated guest session.
/// </summary>
/// <param name="Session">Validated guest session claims authorizing the reservation action.</param>
/// <param name="Reason">Optional guest-provided cancellation reason.</param>
/// <param name="IdempotencyKey">Optional client idempotency key guarding the cancellation.</param>
public sealed record CancelGuestReservationCommand(
    GuestSessionData Session,
    string? Reason,
    string? IdempotencyKey = null
) : ICommand<CancelGuestReservationResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    /// <summary>Gets or sets the resolved idempotency key for guest cancellation.</summary>
    public string? IdempotencyKey { get; set; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    /// <summary>Gets the canonical operation identifier used in durable idempotency records.</summary>
    public string IdempotencyOperationKey => "Venue.GuestCancelReservation";

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.GuestExperience.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful guest reservation cancellation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}
