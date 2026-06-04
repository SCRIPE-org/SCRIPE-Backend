using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Send a 6-digit OTP to the provided email for signup verification.
/// Always returns success (enumeration-safe — never reveals if email exists).
/// Rate-limited: 3 per 15 minutes per email.
/// </summary>
public sealed record SendSignupOtpCommand(string Email) : ICommand<OtpSendResponse>;

/// <summary>
/// Verify the signup email OTP code.
/// On success, returns a signed verification token (15-min TTL) proving email ownership.
/// On failure, increments attempt counter (max 5 attempts).
/// </summary>
public sealed record VerifySignupOtpCommand(string Email, string Code)
    : ICommand<SignupOtpVerificationResult>;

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
    string? PromoCode,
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
    string? IpAddress
) : ICommand<SelfServiceSignupResult>;
