namespace Identity.Application.DTOs.Auth;

// ═══════════════════════════════════════════════════════════════════════════
// Self-Service Signup DTOs
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>
/// Result of email OTP verification during signup.
/// Contains a short-lived signed token that proves email ownership.
/// </summary>
public sealed record SignupOtpVerificationResult(
    bool IsValid,
    /// <summary>
    /// HMAC-signed token proving email ownership.
    /// 15-minute TTL. Must be submitted with the registration request.
    /// Null when verification fails.
    /// </summary>
    string? VerificationToken,
    string? Error
);

/// <summary>
/// Result of subdomain availability check.
/// </summary>
public sealed record SubdomainCheckResult(
    bool Available,
    /// <summary>
    /// Suggested alternative when the subdomain is taken (e.g., "acme-1", "acme-team").
    /// Null when available.
    /// </summary>
    string? Suggestion,
    /// <summary>
    /// Reason the subdomain is unavailable: "taken", "reserved", "invalid_format".
    /// Null when available.
    /// </summary>
    string? Reason
);

/// <summary>
/// Result of successful self-service tenant registration.
/// Contains everything the frontend needs to start the authenticated session.
/// </summary>
public sealed record SelfServiceSignupResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    /// <summary>Encrypted tenant ID</summary>
    string TenantId,
    string TenantCode,
    string TenantName,
    /// <summary>Redirect URL after signup — defaults to "/" (root/hub page)</summary>
    string RedirectUrl,
    /// <summary>The user profile of the newly created admin</summary>
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile
);

/// <summary>
/// Public-facing edition info for the signup plan picker.
/// Excludes internal/admin-only fields.
/// </summary>
public sealed record PublicEditionResponse(
    /// <summary>Encrypted edition ID</summary>
    string Id,
    string Name,
    string? Tagline,
    int Tier,
    /// <summary>Price per month in the smallest currency unit (cents)</summary>
    decimal? MonthlyPrice,
    /// <summary>Price per year in the smallest currency unit (cents)</summary>
    decimal? AnnualPrice,
    /// <summary>ISO 4217 currency code</summary>
    string Currency,
    /// <summary>Trial length in days (0 = no trial)</summary>
    int TrialDays,
    /// <summary>UI badge: "Most Popular", "Best Value", etc.</summary>
    string? Badge,
    /// <summary>Top features to display on the plan card</summary>
    IReadOnlyList<string> TopFeatures,
    /// <summary>
    /// How checkout works: "free" (no payment), "trial" (start trial), 
    /// "checkout" (Stripe payment), "contact-sales" (enterprise)
    /// </summary>
    string CheckoutMode,
    /// <summary>Whether this is the recommended/default plan</summary>
    bool IsRecommended
);

// ═══════════════════════════════════════════════════════════════════════════
// Self-Service Signup Request DTOs (for controller body deserialization)
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Request body for POST /signup/send-otp</summary>
public sealed record SendSignupOtpRequest(string Email);

/// <summary>Request body for POST /signup/verify-otp</summary>
public sealed record VerifySignupOtpRequest(string Email, string Code);

/// <summary>Request body for POST /signup/register</summary>
public sealed record SelfServiceSignupRequest(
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
    string? Timezone
);
