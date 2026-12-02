namespace Identity.Application.Abstractions;

/// <summary>
/// Outcome status when consuming a single-use <see cref="ExternalAuthHandoffTicket"/>.
/// </summary>
public enum ExternalAuthHandoffConsumeStatus
{
    /// <summary>Ticket was verified in constant time and atomically claimed once.</summary>
    Succeeded = 0,

    /// <summary>No ticket exists for the presented code or it has expired.</summary>
    NotFoundOrExpired = 1,

    /// <summary>Ticket state did not match in constant time; ticket was burned defensively.</summary>
    StateMismatch = 2,

    /// <summary>Ticket was already claimed by a prior or concurrent redemption attempt.</summary>
    AlreadyRedeemed = 3,
}
