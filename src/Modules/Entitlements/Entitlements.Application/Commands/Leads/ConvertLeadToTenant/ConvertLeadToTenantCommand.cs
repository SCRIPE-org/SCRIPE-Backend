using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Leads.ConvertLeadToTenant;

/// <summary>
/// Convert a qualified sales lead into a live tenant.
///
/// This command:
///   1. Validates the lead exists and is not already converted or closed.
///   2. Resolves the edition to assign (from lead.EditionKey or the override in this request).
///   3. Dispatches CreateTenantCommand to Identity module via ISender.
///   4. Marks the lead as Converted and stores the resulting TenantId.
///
/// The admin calling this can optionally override the edition and billing cycle.
/// </summary>
public sealed record ConvertLeadToTenantCommand(
    /// <summary>Encrypted lead ID.</summary>
    string LeadId,

    /// <summary>
    /// Encrypted edition ID to assign to the new tenant.
    /// If null, the handler resolves the edition from the lead's EditionKey.
    /// </summary>
    string? EditionId = null,

    /// <summary>
    /// Tenant code (slug). If null, auto-generated from lead company name.
    /// Max 30 chars, lowercase, no spaces.
    /// </summary>
    string? TenantCode = null,

    /// <summary>
    /// Admin's email for the new tenant. Defaults to lead.Email.
    /// </summary>
    string? AdminEmail = null,

    /// <summary>
    /// Billing cycle for the subscription. One of: Monthly, Yearly, Lifetime.
    /// Null = edition default (typically Monthly for Contact Sales).
    /// </summary>
    string? SubscriptionType = null,

    /// <summary>
    /// Currency. Null = USD.
    /// </summary>
    string? Currency = null,

    /// <summary>
    /// Admin notes for this conversion (stored on the lead).
    /// </summary>
    string? ConversionNote = null,

    /// <summary>
    /// Custom negotiated price agreed with the prospect (enterprise deal pricing).
    /// When set, the subscription is marked as custom-priced (IsCustomPrice = true)
    /// and this amount is stored instead of the standard edition price.
    /// Null = use the standard edition price.
    /// </summary>
    decimal? NegotiatedAmount = null,

    /// <summary>
    /// Currency code for the negotiated amount (e.g. "USD", "EUR", "EGP").
    /// Only meaningful when NegotiatedAmount is set.
    /// Null = falls back to Currency field.
    /// </summary>
    string? NegotiatedCurrency = null,

    /// <summary>
    /// Per-feature overrides negotiated with the prospect during the conversion wizard Step 3.
    /// Key = encrypted FeatureId, Value = override string value.
    /// Applied to the tenant via IFeatureOverrideService after provisioning.
    /// Null or empty = use edition defaults for all features.
    /// </summary>
    Dictionary<string, string>? FeatureOverrides = null,

    /// <summary>
    /// Admin override â€” activates subscription without payment.
    /// </summary>
    bool SkipPayment = false
) : ICommand<ConvertLeadToTenantResult>;


/// <summary>Result returned after a successful lead-to-tenant conversion.</summary>
/// <summary>
/// Represents the ConvertLeadToTenantResult type.
/// </summary>
public sealed record ConvertLeadToTenantResult(
    /// <summary>Encrypted ID of the newly created tenant.</summary>
    string TenantId,

    /// <summary>Encrypted ID of the tenant's super-admin user.</summary>
    string AdminId,

    /// <summary>Username of the admin (e.g. "acme_admin").</summary>
    string AdminUsername,

    /// <summary>Email address of the admin.</summary>
    string AdminEmail,

    /// <summary>One-time URL the admin can use to set their password.</summary>
    string AccountSetupUrl,

    /// <summary>Encrypted subscription ID (may be null if edition assignment failed).</summary>
    string? SubscriptionId,

    /// <summary>Non-null if the edition assignment step failed (non-fatal â€” admin can retry).</summary>
    string? EditionAssignmentError = null
);
