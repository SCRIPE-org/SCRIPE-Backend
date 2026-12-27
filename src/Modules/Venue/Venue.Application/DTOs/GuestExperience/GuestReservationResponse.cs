namespace Venue.Application.DTOs;

/// <summary>
/// Public guest reservation view response.
/// Contains only customer-permitted operational and presentation data.
/// Strictly excludes tenant internal IDs, contact IDs, staff notes, and pricing rules.
/// </summary>
public sealed record GuestReservationResponse(
    string ReservationNumber,
    string VenueName,
    string FacilityName,
    string ResourceName,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    string Status,
    int Quantity,
    string? CustomerName,
    GuestFinancialSummaryResponse? FinancialSummary,
    IReadOnlyList<string> AllowedActions,
    bool CanCancel,
    string? Instructions
);
