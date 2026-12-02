namespace Identity.Domain.Entities;

/// <summary>
/// Status progression for QR login sessions.
/// Flow: Pending → Scanned → Approved → Consumed (success)
///       Pending → Expired (timeout)
///       Scanned → Rejected (user denied)
/// </summary>
public enum QrSessionStatus
{
    /// <summary>QR code displayed on desktop, waiting for mobile scan</summary>
    Pending = 0,

    /// <summary>QR scanned on mobile, showing confirmation prompt</summary>
    Scanned = 1,

    /// <summary>User approved on mobile — tokens ready for desktop</summary>
    Approved = 2,

    /// <summary>User explicitly rejected the sign-in request</summary>
    Rejected = 3,

    /// <summary>Session TTL exceeded (5 minutes)</summary>
    Expired = 4,

    /// <summary>Tokens successfully delivered to desktop browser (terminal state)</summary>
    Consumed = 5,
}
