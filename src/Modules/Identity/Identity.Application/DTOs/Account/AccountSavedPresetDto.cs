namespace Identity.Application.DTOs.Account;

/// <summary>
/// Saved workstation layout preset item in /account/preferences.
/// </summary>
/// <param name="Id">Unique identifier of the preset.</param>
/// <param name="Name">Human-readable preset name.</param>
/// <param name="Module">Target workspace module.</param>
/// <param name="IsDefault">Whether this preset is loaded by default.</param>
public sealed record AccountSavedPresetDto(string Id, string Name, string Module, bool IsDefault);
