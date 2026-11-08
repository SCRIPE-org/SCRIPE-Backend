using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountPreferencesQuery"/>.
/// </summary>
public sealed class GetAccountPreferencesQueryHandler
    : IRequestHandler<GetAccountPreferencesQuery, Result<AccountPreferencesDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public GetAccountPreferencesQueryHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<AccountPreferencesDto>> Handle(
        GetAccountPreferencesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(
            adminId,
            _currentUser.TenantId,
            ct
        );
        await _unitOfWork.SaveChangesAsync(ct);

        var hotkeys = new List<AccountHotkeyItemDto>
        {
            new("cmd.palette", "Global Command Palette", "Ctrl+K"),
            new("privacy.blur", "Broadcast Privacy Blur", "Alt+P"),
            new("account.security", "Security & Passkeys", "G then S"),
            new("account.notifications", "Notifications & Quiet Hours", "G then N"),
        };

        if (!string.IsNullOrWhiteSpace(pref.LaunchpadHotkeysJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(pref.LaunchpadHotkeysJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var parsed = new List<AccountHotkeyItemDto>();
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var id = el.TryGetProperty("actionId", out var pId)
                            ? pId.GetString()
                            : null;
                        var label = el.TryGetProperty("label", out var pLbl)
                            ? pLbl.GetString()
                            : null;
                        var combo = el.TryGetProperty("combo", out var pCmb)
                            ? pCmb.GetString()
                            : (
                                el.TryGetProperty("keyCombo", out var pKc)
                                    ? pKc.GetString()
                                    : null
                            );
                        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(label))
                            parsed.Add(new AccountHotkeyItemDto(id, label, combo ?? "Ctrl+K"));
                    }
                    if (parsed.Count > 0)
                        hotkeys = parsed;
                }
            }
            catch (JsonException) { }
        }

        var presets = new List<AccountSavedPresetDto>
        {
            new("preset-exec", "Executive B2B Overview", "Identity", true),
            new("preset-ops", "Multi-Branch Operations", "Venue", false),
        };

        if (!string.IsNullOrWhiteSpace(pref.SavedPresetsJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(pref.SavedPresetsJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var parsed = new List<AccountSavedPresetDto>();
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var id = el.TryGetProperty("id", out var pId) ? pId.GetString() : null;
                        var name = el.TryGetProperty("name", out var pNm)
                            ? pNm.GetString()
                            : null;
                        var mod = el.TryGetProperty("module", out var pMod)
                            ? pMod.GetString()
                            : "Identity";
                        var isDef =
                            el.TryGetProperty("isDefault", out var pDef)
                            && pDef.ValueKind == JsonValueKind.True;
                        if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                            parsed.Add(
                                new AccountSavedPresetDto(id, name, mod ?? "Identity", isDef)
                            );
                    }
                    if (parsed.Count > 0)
                        presets = parsed;
                }
            }
            catch (JsonException) { }
        }

        return new AccountPreferencesDto(
            pref.SchemaVersion,
            pref.ThemeMode,
            pref.AccentHue,
            pref.InterfaceDensity,
            pref.PrivacyBlurEnabled,
            pref.ReducedMotionEnabled,
            pref.TypographyScale,
            pref.LanguageCode,
            pref.OperatingTimezone,
            pref.NumeralSystem,
            pref.CalendarSystem,
            pref.FirstDayOfWeek,
            hotkeys,
            presets
        );
    }
}
