using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;
using Venue.Application.Services;

namespace Venue.Application.Queries;

/// <summary>
/// Retrieves the guest reservation view for an active guest session.
/// </summary>
public sealed record GetGuestReservationViewQuery(
    GuestSessionData Session) : IQuery<Result<GuestReservationResponse>>;

/// <summary>
/// Status of guest access for an operator inspecting a reservation.
/// </summary>
public sealed record GuestAccessStatusResponse(
    bool HasActiveLink,
    DateTime? ExpiresAtUtc,
    DateTime? LastAccessedAtUtc,
    int AccessCount,
    bool IsRevoked);

/// <summary>
/// Operator query to inspect the status of guest access for a reservation.
/// </summary>
public sealed record GetGuestAccessStatusQuery(
    string EncryptedReservationId) : IQuery<Result<GuestAccessStatusResponse>>;
