namespace Identity.Application.DTOs.Account;

/// <summary>
/// Keyboard shortcut mapping item in /account/preferences.
/// </summary>
/// <param name="ActionId">Canonical workstation command identifier.</param>
/// <param name="Label">Human-readable command label.</param>
/// <param name="KeyCombo">Bound key combination sequence.</param>
public sealed record AccountHotkeyItemDto(string ActionId, string Label, string KeyCombo);
