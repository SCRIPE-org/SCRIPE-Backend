namespace Identity.Application.DTOs.Account;

/// <summary>
/// Effective S05 record presentation preferences for the caller's current operating context.
/// Stored independently of Saved Views / Saved Presets and Startup Preferences.
/// </summary>
/// <param name="Global">Global personal record display defaults for the active context.</param>
/// <param name="Registries">Per-registry record display overrides keyed by stable registry key (e.g. "crm.leads").</param>
public sealed record AccountRecordDisplayPreferencesDto(
    RecordDisplayGlobalPreferenceDto Global,
    IReadOnlyDictionary<string, RecordDisplayRegistryOverrideDto> Registries
);
