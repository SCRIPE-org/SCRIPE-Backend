namespace Venue.Application.Services;

/// <summary>
/// Stable payload persisted in Venue's existing idempotency receipt for T01. The versioned
/// fingerprint binds one caller key to one normalized booking draft request without retaining
/// caller-supplied PII in the receipt.
/// </summary>
public sealed record BookingDraftIdempotencyReceipt(
    int FingerprintVersion,
    string RequestFingerprint,
    string EncryptedReservationId
);
