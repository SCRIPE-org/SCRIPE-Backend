using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountPreferencesQuery"/>.
/// Reads administrator workstation and regional preferences without mutating persistence.
/// </summary>
public sealed class GetAccountPreferencesQueryHandler
    : IRequestHandler<GetAccountPreferencesQuery, Result<AccountPreferencesDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ILocalizer _l;
    private readonly AdminLandingResolutionService? _landingResolutionService;
    private readonly IMenuAccessEvaluationService? _menuEvaluationService;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountPreferencesQueryHandler"/>.
    /// </summary>
    public GetAccountPreferencesQueryHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        ILocalizer localizer,
        AdminLandingResolutionService? landingResolutionService = null,
        IMenuAccessEvaluationService? menuEvaluationService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _l = localizer;
        _landingResolutionService = landingResolutionService;
        _menuEvaluationService = menuEvaluationService;
    }

    /// <summary>
    /// Retrieves persisted workstation preferences or safe defaults with zero database writes.
    /// </summary>
    public async Task<Result<AccountPreferencesDto>> Handle(
        GetAccountPreferencesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(adminId, ct);

        var hotkeys = ParseHotkeys(pref?.LaunchpadHotkeysJson);
        var presets = ParsePresets(pref?.SavedPresetsJson);
        var contextKey = Identity.Application.Services.StartupPreferencesHelper.ResolveContextKey(
            _currentUser
        );
        var activeStartupTarget =
            Identity.Application.Services.StartupPreferencesHelper.GetActiveStartupTarget(
                pref?.StartupPreferencesJson,
                contextKey
            );
        var recordDisplay = RecordDisplayPreferencesHelper.GetForContext(
            pref?.RecordDisplayPreferencesJson,
            contextKey
        );

        var isStartupTargetEnforcedByRole = false;
        string? enforcingRoleName = null;
        var startupTargetFallbackActive = false;
        string? startupTargetFallbackReason = null;

        if (_landingResolutionService is not null && _menuEvaluationService is not null)
        {
            var evaluation = await _menuEvaluationService.EvaluateForCurrentUserAsync(ct);
            var effectiveTenantId = _currentUser.ContextTenantId
                ?? _currentUser.ClaimTenantId
                ?? _currentUser.TenantId;
            var landing = await _landingResolutionService.ResolveAsync(
                evaluation,
                pref,
                _currentUser,
                effectiveTenantId,
                includeCandidateTrace: false
            );

            isStartupTargetEnforcedByRole = landing.IsEnforced;
            enforcingRoleName = landing.IsEnforced ? landing.EnforcingRoleName : null;

            var hasSavedPreference =
                !string.IsNullOrWhiteSpace(activeStartupTarget)
                && !string.Equals(
                    activeStartupTarget,
                    "default",
                    StringComparison.OrdinalIgnoreCase
                );
            if (
                !landing.IsEnforced
                && hasSavedPreference
                && !string.Equals(
                    landing.SourceReason,
                    "AdminPreference",
                    StringComparison.OrdinalIgnoreCase
                )
                && landing.WasFallbackApplied
            )
            {
                startupTargetFallbackActive = true;
                startupTargetFallbackReason = landing.FallbackReason;
            }
        }

        return new AccountPreferencesDto(
            pref?.SchemaVersion ?? 5,
            pref?.ThemeMode ?? "dark",
            pref?.AccentHue ?? "lime",
            pref?.InterfaceDensity ?? "comfortable",
            pref?.PrivacyBlurEnabled ?? false,
            pref?.ReducedMotionEnabled ?? false,
            pref?.TypographyScale ?? 100,
            pref?.LanguageCode ?? "en",
            pref?.OperatingTimezone ?? "Africa/Cairo",
            pref?.NumeralSystem ?? "latn",
            pref?.CalendarSystem ?? "gregory",
            pref?.FirstDayOfWeek ?? "saturday",
            pref?.ToastPosition ?? "top-right",
            hotkeys,
            presets,
            pref?.RowVersion,
            ActiveStartupTarget: activeStartupTarget,
            ActiveContextKey: contextKey,
            IsStartupTargetEnforcedByRole: isStartupTargetEnforcedByRole,
            EnforcingRoleName: enforcingRoleName,
            StartupTargetFallbackActive: startupTargetFallbackActive,
            StartupTargetFallbackReason: startupTargetFallbackReason,
            RecordDisplay: recordDisplay,
            HighContrastEnabled: pref?.HighContrastEnabled ?? false,
            FontSizeScale: string.IsNullOrWhiteSpace(pref?.FontSizeScale)
                ? "medium"
                : pref.FontSizeScale,
            SidebarCollapsedByDefault: pref?.SidebarCollapsedByDefault ?? false
        );
    }

    private static List<AccountHotkeyItemDto> ParseHotkeys(string? json)
    {
        var defaults = new List<AccountHotkeyItemDto>
        {
            new("cmd.palette", "Global Command Palette", "Ctrl+K"),
            new("privacy.blur", "Broadcast Privacy Blur", "Alt+P"),
            new("account.security", "Security & Passkeys", "G then S"),
            new("account.notifications", "Notifications & Quiet Hours", "G then N"),
        };

        if (string.IsNullOrWhiteSpace(json))
            return defaults;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return defaults;

            var parsed = new List<AccountHotkeyItemDto>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var id = el.TryGetProperty("actionId", out var pId) ? pId.GetString() : null;
                var label = el.TryGetProperty("label", out var pLbl) ? pLbl.GetString() : null;
                var combo = el.TryGetProperty("combo", out var pCmb)
                    ? pCmb.GetString()
                    : (el.TryGetProperty("keyCombo", out var pKc) ? pKc.GetString() : null);
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(label))
                    parsed.Add(new AccountHotkeyItemDto(id, label, combo ?? "Ctrl+K"));
            }

            return parsed.Count > 0 ? parsed : defaults;
        }
        catch (JsonException)
        {
            return defaults;
        }
    }

    private static List<AccountSavedPresetDto> ParsePresets(string? json)
    {
        var defaults = new List<AccountSavedPresetDto>
        {
            new("preset-exec", "Executive B2B Overview", "Identity", true),
            new("preset-ops", "Multi-Branch Operations", "Venue", false),
        };

        if (string.IsNullOrWhiteSpace(json))
            return defaults;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return defaults;

            var parsed = new List<AccountSavedPresetDto>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var id = el.TryGetProperty("id", out var pId) ? pId.GetString() : null;
                var name = el.TryGetProperty("name", out var pNm) ? pNm.GetString() : null;
                var mod = el.TryGetProperty("module", out var pMod) ? pMod.GetString() : "Identity";
                var isDef =
                    el.TryGetProperty("isDefault", out var pDef)
                    && pDef.ValueKind == JsonValueKind.True;
                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                    parsed.Add(new AccountSavedPresetDto(id, name, mod ?? "Identity", isDef));
            }

            return parsed.Count > 0 ? parsed : defaults;
        }
        catch (JsonException)
        {
            return defaults;
        }
    }
}
