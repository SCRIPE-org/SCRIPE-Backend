namespace Identity.Application.DTOs.Account;

/// <summary>
/// Represents a context-scoped user startup landing preference entry persisted in <c>StartupPreferencesJson</c>.
/// </summary>
public sealed record StartupPreferenceEntryDto(string Target, DateTime UpdatedAtUtc);
