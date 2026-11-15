namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of GET /signup/status — frontend polling response.
/// </summary>
/// <param name="Status">"pending" | "awaiting_payment" | "active" | "failed" | "consumed" | "abandoned" | "unknown"</param>
/// <param name="StatusMessage">Human-readable status description — shown in the finalize/slow degrade UI (U13).</param>
/// <param name="ExpiresAt">UTC expiry of the session. Null for unknown refs. Frontend can show countdown / "link expired" when now > ExpiresAt.</param>
public sealed record SignupStatusResult(
    string Status,
    string? StatusMessage,
    DateTime? ExpiresAt
);
