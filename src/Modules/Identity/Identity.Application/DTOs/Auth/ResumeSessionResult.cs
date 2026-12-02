namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of POST /signup/resume — validates and returns plan snapshot for UI restore.
/// Null is returned by the handler when the ref is unknown / hard-deleted.
/// </summary>
/// <param name="Status">"pending" | "awaiting_payment" | "active" | "failed" | "consumed" | "abandoned" | "unknown"</param>
/// <param name="EditionId">Encrypted edition ID (null if session never had a plan attached).</param>
/// <param name="BillingCycle">"monthly" | "yearly"</param>
/// <param name="Currency">"USD" | "EUR" | "SAR" etc.</param>
/// <param name="ExpiresAt">UTC expiration timestamp.</param>
public sealed record ResumeSessionResult(
    string Status,
    string? EditionId,
    string? BillingCycle,
    string? Currency,
    DateTime? ExpiresAt
);
