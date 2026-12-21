namespace Identity.Application.Abstractions;

/// <summary>
/// Server-side short-lived single-use handoff store for external authentication callbacks.
/// </summary>
public interface IExternalAuthHandoffStore
{
    /// <summary>
    /// Stores <paramref name="ticket"/> keyed by <c>SHA256(code)</c> for up to 120 seconds and returns
    /// the raw <c>(code, state)</c> handle for redirect delivery.
    /// </summary>
    Task<IssuedHandoffHandle> CreateAsync(
        ExternalAuthHandoffTicket ticket,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads the ticket by <c>SHA256(code)</c>, verifies <paramref name="state"/> in constant time,
    /// atomically claims single-use via <c>TryAddAsync</c>, deletes the ticket, and returns the outcome.
    /// </summary>
    Task<ExternalAuthHandoffConsumeResult> ConsumeAsync(
        string code,
        string state,
        CancellationToken ct = default
    );
}
