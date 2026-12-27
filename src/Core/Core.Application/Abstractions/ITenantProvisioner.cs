namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module contract for provisioning a new tenant and its first operational user.
/// Implemented by Identity.Infrastructure and consumed by Entitlements.Application
/// (via DI) to avoid a direct project reference.
///
/// The caller is responsible for supplying an encrypted edition ID — the implementation
/// in Identity will dispatch CreateTenantCommand through AstraFlow and return a typed result.
/// </summary>
public interface ITenantProvisioner
{
    /// <summary>
    /// Create a new tenant, its default operational user, and assign the given edition.
    /// </summary>
    /// <param name="name">Display name of the tenant (e.g. "Acme Inc").</param>
    /// <param name="code">Short slug (e.g. "acme"). Auto-generated if null or empty.</param>
    /// <param name="userEmail">Email address for the tenant's first operational user.</param>
    /// <param name="encryptedEditionId">
    ///   Encrypted edition ID to subscribe to.  Required — even for free editions.
    /// </param>
    /// <param name="subscriptionType">
    ///   Monthly | Yearly | Lifetime | Trial.  Null = edition default.
    /// </param>
    /// <param name="currency">Currency code (e.g. "USD", "EUR"). Null = USD.</param>
    /// <param name="description">Optional description for the tenant.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A <see cref="TenantProvisionResult"/> with the IDs and setup URL.</returns>
    Task<TenantProvisionResult> ProvisionAsync(
        string name,
        string? code,
        string userEmail,
        string encryptedEditionId,
        string? subscriptionType = null,
        string? currency = null,
        string? description = null,
        decimal? negotiatedAmount = null,
        string? negotiatedCurrency = null,
        CancellationToken ct = default,
        bool skipPayment = false
    );
}

/// <summary>Result of a successful tenant provisioning call.</summary>
/// <summary>
/// Represents the TenantProvisionResult type.
/// </summary>
public sealed record TenantProvisionResult(
    /// <summary>Encrypted tenant ID.</summary>
    string TenantId,
    /// <summary>Encrypted operational user ID.</summary>
    string UserId,
    /// <summary>Generated or provided operational username.</summary>
    string OperationalUsername,
    /// <summary>User email address.</summary>
    string UserEmail,
    /// <summary>One-time password-setup URL for the user.</summary>
    string AccountSetupUrl,
    /// <summary>Encrypted subscription ID (null only when edition assignment failed).</summary>
    string? SubscriptionId,
    /// <summary>Non-null when edition assignment failed (non-fatal — user can retry).</summary>
    string? EditionAssignmentError = null
);
