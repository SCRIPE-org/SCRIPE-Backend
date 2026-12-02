namespace Entitlements.Application.Abstractions;

/// <summary>
/// Abstraction for reading the platform's own Stripe account information.
/// Implemented in Infrastructure layer (StripePlatformService).
/// Used by the Platform Stripe Dashboard to show system admins a mirror of their Stripe account.
/// </summary>
public interface IStripePlatformService
{
    /// <summary>Get the platform Stripe account details.</summary>
    Task<PlatformAccountInfo> GetAccountInfoAsync(CancellationToken ct = default);

    /// <summary>Get the platform Stripe balance breakdown.</summary>
    Task<PlatformBalanceInfo> GetBalanceAsync(CancellationToken ct = default);

    /// <summary>Get the most recent balance transactions.</summary>
    Task<List<PlatformBalanceTransaction>> GetRecentTransactionsAsync(
        int limit = 10,
        CancellationToken ct = default
    );

    /// <summary>Get the most recent payouts.</summary>
    Task<List<PlatformPayout>> GetRecentPayoutsAsync(int limit = 5, CancellationToken ct = default);

    /// <summary>Get the Stripe dashboard deep links.</summary>
    PlatformStripeLinks GetDashboardLinks();
}

// ── Result DTOs (placed here to keep Application layer Stripe-SDK-free) ──

/// <summary>
/// Defines utility methods and parameters for the Platform Account Info component within the identity, billing, or system layers.
/// </summary>
public sealed record PlatformAccountInfo(
    string AccountId,
    string? BusinessName,
    string? Email,
    string? Country,
    string? DefaultCurrency,
    bool ChargesEnabled,
    bool PayoutsEnabled,
    bool DetailsSubmitted,
    string? BusinessType,
    string? SupportPhone,
    string? SupportEmail,
    string? SupportUrl,
    string? StatementDescriptor
);

/// <summary>
/// Defines utility methods and parameters for the Platform Balance Info component within the identity, billing, or system layers.
/// </summary>
public sealed record PlatformBalanceInfo(
    List<BalanceAmount> Available,
    List<BalanceAmount> Pending,
    List<BalanceAmount> ConnectReserved
);

/// <summary>
/// Defines utility methods and parameters for the Balance Amount component within the identity, billing, or system layers.
/// </summary>
public sealed record BalanceAmount(string Currency, long Amount);

/// <summary>
/// Defines utility methods and parameters for the Platform Balance Transaction component within the identity, billing, or system layers.
/// </summary>
public sealed record PlatformBalanceTransaction(
    string Id,
    string Type,
    long Amount,
    long Fee,
    long Net,
    string Currency,
    string? Description,
    string? Source,
    DateTime Created,
    string Status
);

/// <summary>
/// Defines utility methods and parameters for the Platform Payout component within the identity, billing, or system layers.
/// </summary>
public sealed record PlatformPayout(
    string Id,
    long Amount,
    string Currency,
    string Status,
    DateTime? ArrivalDate,
    string? Method,
    string? Description,
    string Type,
    DateTime Created
);

/// <summary>
/// Defines utility methods and parameters for the Platform Stripe Links component within the identity, billing, or system layers.
/// </summary>
public sealed record PlatformStripeLinks(
    string Dashboard,
    string Payments,
    string Payouts,
    string Connect,
    string Developers,
    string Webhooks,
    string Events,
    string Customers
);
