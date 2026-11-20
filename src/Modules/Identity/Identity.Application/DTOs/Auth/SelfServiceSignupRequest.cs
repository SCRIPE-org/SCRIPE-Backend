namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/register</summary>
public sealed record SelfServiceSignupRequest(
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
    // Discovery Intelligence from wizard Q1/Q2/Q3 (all optional)
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
);
