using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Send a 6-digit OTP to the provided email for signup verification.
/// Always returns success (enumeration-safe — never reveals if email exists).
/// Rate-limited: 3 per 15 minutes per email.
/// </summary>
public sealed record SendSignupOtpCommand(string Email)
    : ICommand<OtpSendResponse>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Verify the signup email OTP code.
/// On success, returns a signed verification token (15-min TTL) proving email ownership.
/// On failure, increments attempt counter (max 5 attempts).
/// </summary>
public sealed record VerifySignupOtpCommand(string Email, string Code)
    : ICommand<SignupOtpVerificationResult>,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Check if a subdomain is available for registration.
/// Validates format, checks reserved words, and checks existing tenants.
/// </summary>
public sealed record CheckSubdomainAvailabilityQuery(string Subdomain)
    : IQuery<SubdomainCheckResult>;

/// <summary>
/// Register a new tenant via self-service signup.
/// Orchestrates the full provisioning: tenant creation, admin account,
/// roles, permissions, subscription, JWT issuance, and welcome email.
/// </summary>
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
    /// <summary>
    /// Checkout mode resolved by the Host controller before dispatching this command.
    /// "free" | "trial" | "checkout" | "contact-sales"
    /// Set by SelfServiceSignupController after calling IPublicEditionProvider.
    /// Avoids a cross-module dependency from Identity.Application to Entitlements.
    /// </summary>
    string? CheckoutMode,
    // Discovery Intelligence — captured from the onboarding wizard (optional)
    // Used for CRM lead tracking only — NEVER for pricing or access control.
    /// <summary>Category key from Discovery Q1 (e.g. "general", "erp"). Null = skipped.</summary>
    string? BusinessType = null,
    /// <summary>Team size band from Discovery Q2 (e.g. "solo", "2-10", "11-50"). Null = skipped.</summary>
    string? TeamSize = null,
    /// <summary>Primary priority from Discovery Q3 (e.g. "analytics", "security"). Null = skipped.</summary>
    string? PrimaryPriority = null
) : ICommand<SelfServiceSignupResult>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Get pricing context including client's country, recommended currency, and exchange rates.
/// </summary>
public sealed record GetPricingContextQuery(
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<PricingContextResponse>;

/// <summary>
/// Query to list public vertical categories with caching.
/// </summary>
public sealed record GetPublicCategoriesQuery(
    string? Currency,
    string Lang,
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<IReadOnlyList<PublicCategoryDto>>;

/// <summary>
/// Query to list public editions filtered by category and currency.
/// </summary>
public sealed record GetPublicEditionsQuery(
    string? CategoryId,
    string? Currency,
    string Lang,
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : IQuery<IReadOnlyList<PublicEditionDto>>;
