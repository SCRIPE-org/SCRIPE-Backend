namespace Identity.Application.DTOs.Auth;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Self-Service Signup DTOs
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
///
/// Mode = "active"  â†’ free edition: tenant + JWT issued immediately.
///   AccessToken, RefreshToken, ExpiresAt, TenantId, TenantCode, TenantName, RedirectUrl, UserProfile populated.
///   CheckoutUrl and SignupRef are null.
///
/// Mode = "checkout" â†’ trial/paid edition: Stripe Checkout session created.
///   CheckoutUrl (Stripe-hosted URL) and SignupRef (poll token) populated.
///   AccessToken, RefreshToken, ExpiresAt, UserProfile are null (no JWT yet).
/// </summary>
public sealed record SelfServiceSignupResult(
    /// <summary>"active" (free) | "checkout" (trial/paid)</summary>
    string Mode,
    // â”€â”€ active mode fields â”€â”€
    string? AccessToken,
    string? RefreshToken,
    DateTime? ExpiresAt,
    /// <summary>Encrypted tenant ID</summary>
    string? TenantId,
    string? TenantCode,
    string? TenantName,
    /// <summary>Redirect URL after signup â€” defaults to "/" (root/hub page)</summary>
    string? RedirectUrl,
    /// <summary>The user profile of the newly created admin</summary>
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    // â”€â”€ checkout mode fields â”€â”€
    /// <summary>Stripe-hosted Checkout URL. Frontend redirects here for payment/trial.</summary>
    string? CheckoutUrl,
    /// <summary>
    /// Opaque polling token (base64url signed ref).
    /// Frontend stores in sessionStorage and polls GET /signup/status?ref=X.
    /// </summary>
    string? SignupRef
);

/// <summary>
/// Result of GET /signup/status â€” frontend polling response.
/// </summary>
public sealed record SignupStatusResult(
    /// <summary>"pending" | "awaiting_payment" | "active" | "failed" | "consumed" | "abandoned" | "unknown"</summary>
    string Status,
    /// <summary>
    /// Human-readable status description â€” shown in the finalize/slow degrade UI (U13).
    /// </summary>
    string? StatusMessage,
    /// <summary>
    /// UTC expiry of the session. Null for unknown refs.
    /// Frontend can show countdown / "link expired" when now > ExpiresAt.
    /// </summary>
    DateTime? ExpiresAt
);

/// <summary>
/// Result of POST /signup/complete-session â€” JWT issuance after successful payment.
/// </summary>
public sealed record SignupCompleteResult(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    string TenantId,
    string TenantCode,
    string TenantName,
    string RedirectUrl,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile
);

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Self-Service Signup Request DTOs (for controller body deserialization)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>Request body for POST /signup/send-otp</summary>
/// <summary>
/// Represents the SendSignupOtpRequest type.
/// </summary>
public sealed record SendSignupOtpRequest(string Email);

/// <summary>Request body for POST /signup/verify-otp</summary>
/// <summary>
/// Represents the VerifySignupOtpRequest type.
/// </summary>
public sealed record VerifySignupOtpRequest(string Email, string Code);

/// <summary>Request body for POST /signup/register</summary>
/// <summary>
/// Represents the SelfServiceSignupRequest type.
/// </summary>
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


/// <summary>Request body for POST /signup/complete-session</summary>
/// <summary>
/// Represents the CompleteSignupSessionRequest type.
/// </summary>
public sealed record CompleteSignupSessionRequest(
    /// <summary>The signupRef returned during registration (from sessionStorage).</summary>
    string SignupRef
);

/// <summary>Request body for POST /signup/resume</summary>
/// <summary>
/// Represents the ResumeSignupSessionRequest type.
/// </summary>
public sealed record ResumeSignupSessionRequest(
    /// <summary>Resume token (from query param or email link).</summary>
    string ResumeToken
);

/// <summary>Request body for POST /signup/abandon</summary>
/// <summary>
/// Represents the AbandonSignupSessionRequest type.
/// </summary>
public sealed record AbandonSignupSessionRequest(
    string SignupRef
);

/// <summary>Request body for POST /signup/change-plan</summary>
/// <summary>
/// Represents the ChangePlanRequest type.
/// </summary>
public sealed record ChangePlanRequest(
    string SignupRef,
    string NewEditionId,
    string? BillingCycle,
    string? Currency
);

/// <summary>Request body for POST /signup/contact-sales.</summary>
/// <summary>
/// Represents the ContactSalesRequest type.
/// </summary>
public sealed record ContactSalesRequest(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    /// <summary>Edition key slug the prospect expressed interest in (e.g. "enterprise").</summary>
    string? EditionKey,
    string? Message,
    // Discovery Intelligence from wizard Q1/Q2/Q3 (all optional)
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
);


/// <summary>
/// Result of POST /signup/resume â€” validates and returns plan snapshot for UI restore.
/// Null is returned by the handler when the ref is unknown / hard-deleted.
/// </summary>
public sealed record ResumeSessionResult(
    /// <summary>"pending" | "awaiting_payment" | "active" | "failed" | "consumed" | "abandoned" | "unknown"</summary>
    string Status,
    /// <summary>Encrypted edition ID (null if session never had a plan attached).</summary>
    string? EditionId,
    /// <summary>"monthly" | "yearly"</summary>
    string? BillingCycle,
    /// <summary>"USD" | "EUR" | "SAR" etc.</summary>
    string? Currency,
    DateTime? ExpiresAt
);

/// <summary>
/// Internal-only result returned by PrepareChangePlanCommand.
/// Consumed by the Host controller to (a) cancel old Entitlements state
/// and (b) create a new checkout session with the existing tenant.
/// </summary>
public sealed record PrepareChangePlanResult(
    /// <summary>Encrypted Identity tenant ID â€” passed to AssignEditionSelfServiceCommand.</summary>
    string TenantId,
    /// <summary>Encrypted Entitlements subscription ID to cancel (null if session never reached AwaitingPayment).</summary>
    string? SubscriptionId,
    /// <summary>Stripe checkout session ID to expire (null if never created).</summary>
    string? OldCheckoutSessionId,
    /// <summary>Signup email address â€” for the new Stripe checkout customer email field.</summary>
    string CustomerEmail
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

// â”€â”€ Pricing Context DTOs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>Full response from the pricing-context endpoint.</summary>
/// <summary>
/// Represents the PricingContextResponse type.
/// </summary>
public sealed record PricingContextResponse(
    string? DetectedCountry,
    string RecommendedCurrency,
    IReadOnlyList<SupportedCurrencyDto> SupportedCurrencies
);

/// <summary>A single supported currency with display metadata and real-time exchange rate.</summary>
/// <summary>
/// Represents the SupportedCurrencyDto type.
/// </summary>
public sealed record SupportedCurrencyDto(
    string Code,
    string Symbol,
    string NameEn,
    string NameAr,
    decimal RateFromUsd
);
