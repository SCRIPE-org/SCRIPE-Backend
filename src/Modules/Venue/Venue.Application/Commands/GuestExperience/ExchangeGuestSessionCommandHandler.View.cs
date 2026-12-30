using Core.Application.Common;
using Microsoft.Extensions.Logging;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Venue.Domain.Entities;

namespace Venue.Application.Commands;

/// <summary>
/// Reservation preview projection helpers for <see cref="ExchangeGuestSessionCommandHandler"/>.
/// </summary>
public sealed partial class ExchangeGuestSessionCommandHandler
{
    private async Task<Result<ExchangeGuestSessionResponse>> BuildSessionResponseAsync(
        Guid tenantId,
        GuestReservationAccess access,
        Reservation reservation,
        SchedulableResource resource,
        Facility? facility,
        VenueProfile venueProfile,
        DateTime nowUtc,
        CancellationToken ct
    )
    {
        // Fetch display names and financial summary without leaking internal IDs
        var contactResult = await _contactReader.GetByIdAsync(
            tenantId,
            reservation.CustomerContactId,
            ct
        );
        var customerName = contactResult.IsSuccess ? contactResult.Value.DisplayName : null;

        var financialSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            tenantId,
            reservation,
            _financeReader,
            _capabilityResolver,
            ct
        );

        var canCancel =
            access.CanPerform("Cancel")
            && venueProfile.ExposeCancellationToGuests
            && reservation.CanTransitionTo(ReservationStatus.Cancelled);
        var allowedActions = canCancel ? new[] { "View", "Cancel" } : new[] { "View" };

        var reservationView = new GuestReservationResponse(
            ReservationNumber: reservation.ReservationNumber,
            VenueName: venueProfile.Name,
            FacilityName: facility?.Name ?? venueProfile.Name,
            ResourceName: resource.Name,
            StartUtc: reservation.RequestedStartUtc,
            EndUtc: reservation.RequestedEndUtc,
            TimeZoneId: resource.SlotPolicy?.TimeZoneId ?? "UTC",
            Status: reservation.Status.ToString(),
            Quantity: reservation.Quantity,
            CustomerName: customerName,
            FinancialSummary: financialSummary,
            AllowedActions: allowedActions,
            CanCancel: canCancel,
            Instructions: venueProfile.Description
        );

        // Issue 1-hour session token
        var sessionExpiresAt =
            nowUtc.AddHours(1) < access.ExpiresAtUtc ? nowUtc.AddHours(1) : access.ExpiresAtUtc;
        var sessionToken = _sessionService.CreateSessionToken(
            access.Id,
            tenantId,
            reservation.Id,
            sessionExpiresAt
        );

        _logger.LogInformation(
            "Guest session successfully exchanged for GuestAccessId {GuestAccessId}, ReservationId {ReservationId}.",
            access.Id,
            reservation.Id
        );

        return Result.Success(
            new ExchangeGuestSessionResponse(sessionToken, sessionExpiresAt, reservationView)
        );
    }
}
