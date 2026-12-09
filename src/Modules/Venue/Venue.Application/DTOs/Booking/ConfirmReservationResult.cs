using Core.Domain.Enums;

namespace Venue.Application.Commands;

/// <summary>
/// Result of a successful <see cref="ConfirmReservationCommand"/>.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation.</param>
/// <param name="BookingHoldId">Encrypted identifier of the converted booking hold.</param>
/// <param name="SettlementMode">Authoritative commercial settlement mode resolved for this reservation.</param>
/// <param name="ExternalSettlementStatus">External settlement confirmation status.</param>
/// <param name="ExternalSettlementReference">Optional confirmed external settlement reference.</param>
public sealed record ConfirmReservationResult(
    string ReservationId,
    string BookingHoldId,
    CommercialSettlementMode SettlementMode = CommercialSettlementMode.NativeFinance,
    ExternalSettlementStatus ExternalSettlementStatus = ExternalSettlementStatus.NotApplicable,
    string? ExternalSettlementReference = null
);
