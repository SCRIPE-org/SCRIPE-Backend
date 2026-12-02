namespace Identity.Application.Services;

/// <summary>
/// Cache model tracking account setup email resend attempts within the active rate-limit window.
/// </summary>
public sealed record AccountSetupRateLimitState(int Count, DateTime WindowStartUtc);
