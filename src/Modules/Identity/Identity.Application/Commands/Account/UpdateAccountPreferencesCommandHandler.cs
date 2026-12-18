using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="UpdateAccountPreferencesCommand"/>.
/// </summary>
public sealed class UpdateAccountPreferencesCommandHandler
    : IRequestHandler<UpdateAccountPreferencesCommand, Result<AccountPreferencesDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISender _sender;
    private readonly ILocalizer _l;
    private readonly Identity.Application.Services.LandingTargetValidator? _landingTargetValidator;
    private readonly Identity.Application.Queries.Menu.IMenuAccessEvaluationService? _menuEvaluationService;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAccountPreferencesCommandHandler"/>.
    /// </summary>
    public UpdateAccountPreferencesCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ISender sender,
        ILocalizer localizer,
        Identity.Application.Services.LandingTargetValidator? landingTargetValidator = null,
        Identity.Application.Queries.Menu.IMenuAccessEvaluationService? menuEvaluationService =
            null,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _l = localizer;
        _landingTargetValidator = landingTargetValidator;
        _menuEvaluationService = menuEvaluationService;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Updates workstation and regional formatting preferences after verifying optimistic concurrency.
    /// </summary>
    public async Task<Result<AccountPreferencesDto>> Handle(
        UpdateAccountPreferencesCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                ResolveText(
                    "auth.impersonationWriteForbidden",
                    "Account preferences cannot be modified while impersonating another admin."
                )
            );

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(
            adminId,
            _currentUser.TenantId,
            ct
        );
        var p = request.Payload;
        var expectedRowVersion = p.RowVersion ?? request.RowVersion;

        if (
            expectedRowVersion is { Length: > 0 }
            && !AccountConcurrencyHelper.MatchesVersion(pref.RowVersion, expectedRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: Your workstation preferences were modified by another session. Please refresh and retry."
            );
        }

        if (p.ClearStartupTarget || p.StartupTarget is not null)
        {
            var contextKey =
                Identity.Application.Services.StartupPreferencesHelper.ResolveContextKey(
                    _currentUser
                );
            string? normalizedStartupTarget = null;

            if (!p.ClearStartupTarget)
            {
                if (
                    !Identity.Application.Services.LandingTargetParser.TryParse(
                        p.StartupTarget,
                        out var parsed
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.InvalidLandingTarget,
                        ResolveText(
                            "account.invalidStartupTarget",
                            "The selected startup destination is invalid or unavailable in your current context."
                        )
                    );
                }

                if (
                    parsed.Kind
                    is Identity.Application.Services.LandingTargetKind.Default
                        or Identity.Application.Services.LandingTargetKind.Hub
                )
                {
                    normalizedStartupTarget = parsed.NormalizedToken;
                }
                else
                {
                    if (_landingTargetValidator is null || _menuEvaluationService is null)
                    {
                        return Error.Validation(
                            ErrorCodes.InvalidLandingTarget,
                            ResolveText(
                                "account.invalidStartupTarget",
                                "The selected startup destination is invalid or unavailable in your current context."
                            )
                        );
                    }

                    var evaluation = await _menuEvaluationService.EvaluateForCurrentUserAsync(ct);
                    var validationResult =
                        await _landingTargetValidator.ValidateForAdminPreferenceAsync(
                            p.StartupTarget,
                            evaluation,
                            _l
                        );
                    if (validationResult.IsFailure)
                        return validationResult.Error;

                    normalizedStartupTarget = validationResult.Value;
                }
            }

            var serializedStartupJson =
                Identity.Application.Services.StartupPreferencesHelper.ApplyAndSerialize(
                    pref.StartupPreferencesJson,
                    contextKey,
                    normalizedStartupTarget,
                    p.ClearStartupTarget,
                    out var exceedsByteLimit
                );

            if (exceedsByteLimit)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    ResolveText(
                        "account.startupPreferencesTooLarge",
                        "Startup preferences exceed the maximum 4000-byte storage limit."
                    )
                );
            }

            pref.StartupPreferencesJson = serializedStartupJson;
        }

        if (!string.IsNullOrWhiteSpace(p.ThemeMode))
            pref.ThemeMode = p.ThemeMode.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.AccentHue))
            pref.AccentHue = p.AccentHue.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.InterfaceDensity))
            pref.InterfaceDensity = p.InterfaceDensity.Trim().ToLowerInvariant();
        if (p.PrivacyBlurEnabled.HasValue)
            pref.PrivacyBlurEnabled = p.PrivacyBlurEnabled.Value;
        if (p.ReducedMotionEnabled.HasValue)
            pref.ReducedMotionEnabled = p.ReducedMotionEnabled.Value;
        if (p.TypographyScale.HasValue)
            pref.TypographyScale = Math.Clamp(p.TypographyScale.Value, 90, 140);
        if (!string.IsNullOrWhiteSpace(p.LanguageCode))
            pref.LanguageCode = p.LanguageCode.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.OperatingTimezone))
            pref.OperatingTimezone = p.OperatingTimezone.Trim();
        if (!string.IsNullOrWhiteSpace(p.NumeralSystem))
            pref.NumeralSystem = p.NumeralSystem.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.CalendarSystem))
            pref.CalendarSystem = p.CalendarSystem.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.FirstDayOfWeek))
            pref.FirstDayOfWeek = p.FirstDayOfWeek.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(p.ToastPosition))
            pref.ToastPosition = p.ToastPosition.Trim().ToLowerInvariant();

        if (p.Hotkeys is not null)
        {
            var serializedHotkeys = JsonSerializer.Serialize(
                p.Hotkeys.Select(static h => new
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

        if (p.SavedPresets is not null)
        {
            var serializedPresets = JsonSerializer.Serialize(
                p.SavedPresets.Select(static s => new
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

        if (p.RecordDisplay is not null)
        {
            var contextKey = StartupPreferencesHelper.ResolveContextKey(_currentUser);
            var serializedRecordDisplay = RecordDisplayPreferencesHelper.ApplyFullContextUpdate(
                pref.RecordDisplayPreferencesJson,
                contextKey,
                p.RecordDisplay,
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

        pref.SchemaVersion = 5;
        pref.AdvanceRowVersion();

        var conflict = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "Your workstation preferences were modified by another session. Please refresh and retry.",
            ct
        );
        if (conflict is not null)
            return conflict;

        if (_navCacheStampService is not null)
            await _navCacheStampService.BumpUserAsync(adminId, ct);

        return await _sender.Send(new GetAccountPreferencesQuery(), ct);
    }

    private string ResolveText(string key, string fallback)
    {
        var localized = _l[key];
        return
            string.IsNullOrWhiteSpace(localized)
            || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
