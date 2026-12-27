namespace Core.Application.Abstractions;

/// <summary>
/// Core abstraction for resolving basic customer account information (Name, Email)
/// without requiring a direct dependency on Identity.Domain.
///
/// Used by Entitlements query handlers that need to display customer account names
/// in subscription list/detail views while respecting module boundaries
/// (CustomerAccountSubscription stores only a plain Guid UserId with no FK to Identity.CustomerAccount).
///
/// Implementation lives in Identity.Infrastructure where ICustomerAccountRepository is available.
/// </summary>
public interface ICustomerAccountInfoResolver
{
    /// <summary>
    /// Resolves basic info for a single customer account.
    /// Returns null if the account does not exist.
    /// </summary>
    Task<CustomerAccountBasicInfo?> GetByIdAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch resolves basic info for multiple customer accounts.
    /// Returns a dictionary keyed by customer account ID; missing accounts are omitted.
    /// Optimized for N+1 avoidance in paginated list queries.
    /// </summary>
    Task<Dictionary<Guid, CustomerAccountBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> customerAccountIds,
        CancellationToken ct = default
    );
}

/// <summary>
/// Lightweight customer account info record — contains only the fields that
/// cross-module consumers (subscriptions, billing, audit) actually need.
/// No sensitive data (password hashes, tokens, etc.) is exposed.
/// </summary>
public record CustomerAccountBasicInfo(string Name, string Email);
