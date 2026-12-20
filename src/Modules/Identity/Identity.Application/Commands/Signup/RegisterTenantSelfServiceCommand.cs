using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Register a new tenant via self-service signup.
/// Orchestrates the full provisioning: tenant creation, admin account,
/// roles, permissions, subscription, JWT issuance, and welcome email.
/// </summary>
/// <param name="EditionId">Optional encrypted edition identifier selected during signup.</param>
/// <param name="BillingCycle">Requested billing cycle ("monthly" or "yearly").</param>
/// <param name="Currency">Requested billing currency code.</param>
/// <param name="FullName">Full name of the registering owner administrator.</param>
/// <param name="Email">Verified email address of the registering administrator.</param>
/// <param name="Password">Initial administrator password.</param>
/// <param name="AcceptTerms">Indicates acceptance of the platform terms of service.</param>
/// <param name="MarketingOptIn">Indicates consent to marketing communications.</param>
/// <param name="EmailVerificationToken">Signed email OTP verification token.</param>
/// <param name="WorkspaceName">Display name for the new tenant workspace.</param>
/// <param name="Subdomain">Requested tenant subdomain and code.</param>
/// <param name="Username">Optional preferred username override.</param>
/// <param name="Region">Optional deployment or business region.</param>
/// <param name="DefaultLocale">Optional default UI locale code.</param>
/// <param name="Timezone">Optional default workspace timezone identifier.</param>
/// <param name="DeviceInfo">Optional client device metadata.</param>
/// <param name="IpAddress">Optional client IP address.</param>
/// <param name="CheckoutMode">Checkout mode resolved by the host controller ("free", "trial", "checkout", or "contact-sales").</param>
/// <param name="BusinessType">Optional business category key from Discovery Q1 (e.g. "general", "erp").</param>
/// <param name="TeamSize">Optional team size band from Discovery Q2 (e.g. "solo", "2-10", "11-50").</param>
/// <param name="PrimaryPriority">Optional primary priority from Discovery Q3 (e.g. "analytics", "security").</param>
public sealed record RegisterTenantSelfServiceCommand(
    // Plan selection (Step 1)
    string? EditionId,
    string? BillingCycle,
    string? Currency,
    // Account (Step 2)
    string FullName,
    string Email,
    string Password,
    bool AcceptTerms,
    bool MarketingOptIn,
    // Verification (Step 3)
    string EmailVerificationToken,
    // Workspace (Step 4)
    string WorkspaceName,
    string Subdomain,
    string? Username,
    string? Region,
    string? DefaultLocale,
    string? Timezone,
    // Meta (populated by controller)
    string? DeviceInfo,
    string? IpAddress,
    // Checkout mode resolved before dispatch ("free" | "trial" | "checkout" | "contact-sales")
    string? CheckoutMode,
    // Discovery Intelligence — captured from the onboarding wizard (optional)
    // Used for CRM lead tracking only — NEVER for pricing or access control.
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
)
    : ICommand<SelfServiceSignupResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when self-service signup creates a tenant.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "Admin:", "SignupSessions:"];
}
