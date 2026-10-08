namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module contract for provisioning a new tenant and its first admin user.
/// Implemented by Identity.Infrastructure and consumed by Entitlements.Application
/// (via DI) to avoid a direct project reference.
///
/// The caller is responsible for supplying an encrypted edition ID â€” the implementation
/// in Identity will dispatch CreateTenantCommand through AstraFlow and return a typed result.
/// </summary>
public interface ITenantProvisioner
{
    /// <summary>
    /// Create a new tenant, its default admin user, and assign the given edition.
    /// </summary>
    /// <param name="name">Display name of the tenant (e.g. "Acme Inc").</param>
    /// <param name="code">Short slug (e.g. "acme"). Auto-generated if null or empty.</param>
    /// <param name="adminEmail">Email address for the tenant's first admin user.</param>
    /// <param name="encryptedEditionId">
    ///   Encrypted edition ID to subscribe to.  Required â€” even for free editions.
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
        string adminEmail,
        string encryptedEditionId,
        string? subscriptionType = null,
        string? currency = null,
        string? description = null,
        decimal? negotiatedAmount = null,
        string? negotiatedCurrency = null,
        CancellationToken ct = default,
        bool skipPayment = false);
}

/// <summary>Result of a successful tenant provisioning call.</summary>
/// <summary>
/// Represents the TenantProvisionResult type.
/// </summary>
public sealed record TenantProvisionResult(
    /// <summary>Encrypted tenant ID.</summary>
    string TenantId,

    /// <summary>Encrypted admin user ID.</summary>
    string AdminId,

    /// <summary>Generated or provided admin username.</summary>
    string AdminUsername,

    /// <summary>Admin email address.</summary>
    string AdminEmail,

    /// <summary>One-time password-setup URL for the admin.</summary>
    string AccountSetupUrl,

    /// <summary>Encrypted subscription ID (null only when edition assignment failed).</summary>
    string? SubscriptionId,

    /// <summary>Non-null when edition assignment failed (non-fatal â€” admin can retry).</summary>
    string? EditionAssignmentError = null
);
