namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Stripe Connect abstraction for tenant-managed end-user payment collection.
/// Enables tenants to accept payments from their end-users with the platform
/// taking a configurable commission.
///
/// Flow:
/// 1. Tenant Admin enables online payments → creates Connected Account
/// 2. Tenant completes Stripe's KYC onboarding
/// 3. End-user subscribes to a tenant plan → pays via Stripe Checkout on connected account
/// 4. Platform fee deducted automatically → tenant receives net payout
///
/// Default implementation uses Stripe Connect (Standard type).
/// </summary>
public interface IConnectedAccountService
{
    // ── Onboarding ──

    /// <summary>
    /// Creates a Stripe Connected Account for a tenant.
    /// Returns the account ID. Tenant must complete onboarding before accepting payments.
    /// </summary>
    Task<ConnectedAccountResult> CreateConnectedAccountAsync(
        Guid tenantId,
        string email,
        string businessName,
        string country,
        CancellationToken ct = default);

    /// <summary>
    /// Generates an onboarding link for the tenant to complete Stripe's KYC verification.
    /// The link expires — tenant must complete onboarding before expiry.
    /// </summary>
    Task<AccountOnboardingResult> CreateOnboardingLinkAsync(
        string accountId,
        string returnUrl,
        string refreshUrl,
        CancellationToken ct = default);

    /// <summary>
    /// Retrieves the current status of a connected account (charges enabled, payouts enabled, etc.).
    /// Used to check if the tenant has completed onboarding.
    /// </summary>
    Task<AccountStatusResult> GetAccountStatusAsync(
        string accountId,
        CancellationToken ct = default);

    // ── Checkout (Tenant → End-User) ──

    /// <summary>
    /// Creates a Stripe Checkout session on the connected account.
    /// The platform fee (application_fee_amount) is deducted automatically.
    /// </summary>
    Task<CheckoutSessionResult> CreateConnectedCheckoutAsync(
        CreateConnectedCheckoutRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a billing portal session on the connected account for end-user self-service.
    /// </summary>
    Task<BillingPortalResult> CreateConnectedBillingPortalAsync(
        string customerId,
        string connectedAccountId,
        string returnUrl,
        CancellationToken ct = default);

    // ── Customer on Connected Account ──

    /// <summary>
    /// Creates a customer on the connected account (not the platform account).
    /// Each end-user has a separate Stripe Customer on the tenant's connected account.
    /// </summary>
    Task<string> CreateConnectedCustomerAsync(
        string connectedAccountId,
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default);

    // ── Payouts & Revenue ──

    /// <summary>
    /// Retrieves the available and pending balance for a connected account.
    /// </summary>
    Task<BalanceResult> GetAccountBalanceAsync(
        string accountId,
        CancellationToken ct = default);

    /// <summary>
    /// Lists recent payouts for a connected account.
    /// </summary>
    Task<IReadOnlyList<PayoutResult>> ListPayoutsAsync(
        string accountId,
        int limit = 10,
        CancellationToken ct = default);
}
