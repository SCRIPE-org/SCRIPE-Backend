namespace Identity.Application.Abstractions;

/// <summary>
/// Distributed, single-use store for <see cref="ExternalAuthStateTicket"/>s (10-minute TTL).
/// </summary>
public interface IExternalAuthStateStore
{
    /// <summary>
    /// Persists the ticket and returns the opaque, unguessable <c>state</c> handle to hand to the external IdP
    /// (OIDC <c>state</c> parameter or SAML <c>RelayState</c>).
    /// </summary>
    Task<string> CreateAsync(ExternalAuthStateTicket ticket, CancellationToken ct = default);

    /// <summary>
    /// Atomically consumes the ticket: returns it exactly once, then it is gone (replay returns <c>null</c>).
    /// Unknown, expired or already-consumed handles return <c>null</c>.
    /// </summary>
    Task<ExternalAuthStateTicket?> ConsumeAsync(string state, CancellationToken ct = default);
}
