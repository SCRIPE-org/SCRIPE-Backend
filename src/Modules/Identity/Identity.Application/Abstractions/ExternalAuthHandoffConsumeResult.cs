namespace Identity.Application.Abstractions;

/// <summary>
/// Result of consuming a single-use <see cref="ExternalAuthHandoffTicket"/>.
/// </summary>
/// <param name="Status">Atomic consume outcome.</param>
/// <param name="Ticket">Populated only when <see cref="Status"/> is <see cref="ExternalAuthHandoffConsumeStatus.Succeeded"/>.</param>
public sealed record ExternalAuthHandoffConsumeResult(
    ExternalAuthHandoffConsumeStatus Status,
    ExternalAuthHandoffTicket? Ticket = null
)
{
    /// <summary>Gets whether redemption succeeded with a non-null ticket.</summary>
    public bool Succeeded =>
        Status == ExternalAuthHandoffConsumeStatus.Succeeded && Ticket is not null;
}
