using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>One capacity-occupying reservation block. Cross-module values remain encrypted IDs.</summary>
public sealed record OperationsCalendarBlockResponse(
    string ReservationId,
    string ReservationNumber,
    string ResourceId,
    ReservationStatus Status,
    DateTime StartUtc,
    DateTime EndUtc,
    int Quantity,
    string CustomerContactId,
    DateTime? HoldExpiresAtUtc
);
