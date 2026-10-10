namespace Venue.Application.DTOs;

/// <summary>
/// Sanitized, customer-permitted financial summary for a guest reservation view.
/// Excludes internal IDs, invoice IDs, and ledger line details.
/// </summary>
public sealed record GuestFinancialSummaryResponse(
    string? InvoiceNumber,
    string CurrencyCode,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    string Status);

/// <summary>
/// Public guest reservation view response.
/// Contains only customer-permitted operational and presentation data.
/// Strictly excludes tenant internal IDs, party IDs, staff notes, and pricing rules.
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
    string? Instructions);

/// <summary>
/// Request payload to exchange a fragment bearer token for a scoped guest session.
/// </summary>
public sealed record ExchangeGuestSessionRequest(string Token);

/// <summary>
/// Response returned upon successful token exchange.
/// Contains the session token, expiry timestamp, and the pre-loaded reservation view.
/// </summary>
public sealed record ExchangeGuestSessionResponse(
    string GuestSessionToken,
    DateTime ExpiresAtUtc,
    GuestReservationResponse Reservation);

/// <summary>
/// Request payload to cancel a reservation from the guest experience channel.
/// </summary>
public sealed record CancelGuestReservationRequest(
    string? Reason,
    string? IdempotencyKey);

/// <summary>
/// Response returned upon successful guest cancellation.
/// </summary>
public sealed record CancelGuestReservationResponse(
    string ReservationNumber,
    string Status);

/// <summary>
/// Operator response when generating a secure guest reservation link.
/// </summary>
public sealed record GenerateGuestAccessResponse(
    string GuestAccessLink,
    DateTime ExpiresAtUtc);

/// <summary>
/// Operator request to send/resend a guest link via communication channels.
/// </summary>
public sealed record SendGuestLinkRequest(
    string? RecipientEmail);

/// <summary>
/// Operator response when dispatching a guest link.
/// </summary>
public sealed record SendGuestLinkResponse(
    bool Sent,
    string? Recipient);
