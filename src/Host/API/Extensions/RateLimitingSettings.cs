namespace API.Extensions;

/// <summary>
/// Rate limiting settings bound from the <c>RateLimiting</c> configuration section.
/// </summary>
public class RateLimitingSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "RateLimiting";

    /// <summary>Master switch to enable or disable rate limiting.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Global limit: max requests per minute for entire application (DDoS ceiling).</summary>
    public int GlobalLimit { get; set; } = 1000;

    /// <summary>Per-IP limit: max requests per minute per IP address.</summary>
    public int PerIpLimit { get; set; } = 200;

    /// <summary>Login limit: max login + 2FA-verify attempts per 5 minutes per IP.</summary>
    public int LoginLimit { get; set; } = 10;

    /// <summary>Read limit: max GET requests per minute per user or IP.</summary>
    public int ReadLimit { get; set; } = 200;

    /// <summary>Mutation limit: max create/update/delete requests per minute per user or IP.</summary>
    public int MutationLimit { get; set; } = 30;

    /// <summary>Per-user sliding-window limit: max total requests per minute per authenticated user.</summary>
    public int PerUserLimit { get; set; } = 100;

    /// <summary>Export limit: max export/download/report requests per minute per user.</summary>
    public int ExportHeavyLimit { get; set; } = 5;

    /// <summary>Webhook limit: max webhook POSTs per minute per IP.</summary>
    public int WebhookLimit { get; set; } = 500;

    /// <summary>Signup limit: max signup attempts per hour per IP (prevents tenant spam).</summary>
    public int SignupLimit { get; set; } = 3;

    /// <summary>Phone OTP send limit: max SMS OTP sends per 15 min per IP (prevents SMS bombing).</summary>
    public int PhoneOtpSendLimit { get; set; } = 3;

    /// <summary>Passkey auth limit: max WebAuthn auth attempts per 15 min per IP.</summary>
    public int PasskeyAuthLimit { get; set; } = 12;

    /// <summary>QR poll limit: max QR session status checks per minute per IP.</summary>
    public int QrPollLimit { get; set; } = 60;

    /// <summary>Password reset / recovery limit: max attempts per window per IP.</summary>
    public int PasswordResetLimit { get; set; } = 5;

    /// <summary>Password reset limiter window duration in minutes.</summary>
    public int PasswordResetWindowMinutes { get; set; } = 15;

    /// <summary>Token refresh / logout limit: max requests per minute per IP.</summary>
    public int TokenRefreshLimit { get; set; } = 20;

    /// <summary>
    /// Token refresh per-token-hash burst limit per minute per IP (applied to cookie and body refresh calls).
    /// </summary>
    public int TokenRefreshPerTokenLimit { get; set; } = 10;

    /// <summary>
    /// NAT-safe aggregate token refresh limit per minute per client IP (prevents false 429s under shared NAT).
    /// </summary>
    public int TokenRefreshNatLimit { get; set; } = 120;

    /// <summary>Public pre-auth discovery limit: max branding/OIDC-provider lookups per minute per IP.</summary>
    public int PublicDiscoveryLimit { get; set; } = 60;

    /// <summary>Public account-setup limit: max token validation/activation attempts per window per IP.</summary>
    public int AccountSetupLimit { get; set; } = 20;

    /// <summary>Public account-setup limiter window duration in minutes.</summary>
    public int AccountSetupWindowMinutes { get; set; } = 5;

    /// <summary>
    /// Fail closed (HTTP 429) if the Redis rate-limit counter store encounters an error at runtime.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool FailClosedWhenStoreUnavailable { get; set; } = true;
}
