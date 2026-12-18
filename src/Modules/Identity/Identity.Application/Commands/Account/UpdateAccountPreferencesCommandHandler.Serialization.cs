using System.Text;
using System.Text.Json;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Collection and S05 record-display JSON serialization helpers for
/// <see cref="UpdateAccountPreferencesCommandHandler"/>.
/// </summary>
public sealed partial class UpdateAccountPreferencesCommandHandler
{
    private Error? ApplyCollectionsAndRecordDisplay(
        AdminPreference pref,
        UpdateAccountPreferencesRequest payload
    )
    {
        if (payload.Hotkeys is not null)
        {
            var serializedHotkeys = JsonSerializer.Serialize(
                payload.Hotkeys.Select(static h => new
                {
                    actionId = h.ActionId,
                    label = h.Label,
                    combo = h.KeyCombo,
                })
            );
            if (Encoding.UTF8.GetByteCount(serializedHotkeys) > 4000)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Hotkeys exceed the maximum 4000-byte storage limit."
                );
            }

            pref.LaunchpadHotkeysJson = serializedHotkeys;
        }

        if (payload.SavedPresets is not null)
        {
            var serializedPresets = JsonSerializer.Serialize(
                payload.SavedPresets.Select(static s => new
                {
                    id = s.Id,
                    name = s.Name,
                    module = s.Module,
                    isDefault = s.IsDefault,
                })
            );
            if (Encoding.UTF8.GetByteCount(serializedPresets) > 4000)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Saved presets exceed the maximum 4000-byte storage limit."
                );
            }

            pref.SavedPresetsJson = serializedPresets;
        }

        if (payload.RecordDisplay is not null)
        {
            var contextKey = StartupPreferencesHelper.ResolveContextKey(_currentUser);
            var serializedRecordDisplay = RecordDisplayPreferencesHelper.ApplyFullContextUpdate(
                pref.RecordDisplayPreferencesJson,
                contextKey,
                payload.RecordDisplay,
                out var recordDisplayTooLarge
            );
            if (recordDisplayTooLarge)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Record display preferences exceed the maximum 4000-byte storage limit."
                );
            }

            pref.RecordDisplayPreferencesJson = serializedRecordDisplay;
        }

        return null;
    }
}
