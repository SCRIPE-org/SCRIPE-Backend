namespace Identity.Application.Services;

/// <summary>
/// Cache model tracking the timestamp of the most recent account setup email dispatch.
/// </summary>
public sealed record AccountSetupCooldownState(DateTime SentAtUtc);
