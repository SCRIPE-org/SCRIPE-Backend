using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;
using Venue.Application.Services;

namespace Venue.Application.Queries;

/// <summary>
/// Retrieves the guest reservation view for an active guest session.
/// </summary>
public sealed record GetGuestReservationViewQuery(GuestSessionData Session)
    : IQuery<Result<GuestReservationResponse>>;
