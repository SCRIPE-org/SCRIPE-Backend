namespace ResourceSchedulingBooking.Domain.Entities;

/// <summary>
/// Lifecycle of a single <see cref="BookingHold"/> row — narrower than
/// <see cref="ReservationStatus"/> because a hold's own state only needs to answer "is the
/// capacity/quota this hold reserved still in effect". Explicit integer values per architecture
/// rule BE-026.
/// </summary>
public enum BookingHoldStatus
{
    /// <summary>Capacity and quota are reserved and not yet converted or released.</summary>
    Active = 0,

    /// <summary>(Future — T06.) The hold converted into a Confirmed reservation.</summary>
    Converted = 1,

    /// <summary>(Future — explicit release/cancel.) The operator or system released the hold before expiry.</summary>
    Released = 2,

    /// <summary>(Future — hold-expiry job.) The hold lapsed at <see cref="BookingHold.ExpiresAtUtc"/> without conversion.</summary>
    Expired = 3,
}
