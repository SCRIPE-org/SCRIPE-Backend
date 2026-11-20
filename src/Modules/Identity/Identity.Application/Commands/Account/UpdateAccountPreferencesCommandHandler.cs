using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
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

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAccountPreferencesCommandHandler"/>.
    /// </summary>
    public UpdateAccountPreferencesCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ISender sender,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _l = localizer;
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
            pref.LaunchpadHotkeysJson = JsonSerializer.Serialize(
                p.Hotkeys.Select(static h => new
                {
                    actionId = h.ActionId,
                    label = h.Label,
                    combo = h.KeyCombo,
                })
            );
        }

        if (p.SavedPresets is not null)
        {
            pref.SavedPresetsJson = JsonSerializer.Serialize(
                p.SavedPresets.Select(static s => new
                {
                    id = s.Id,
                    name = s.Name,
                    module = s.Module,
                    isDefault = s.IsDefault,
                })
            );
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

        return await _sender.Send(new GetAccountPreferencesQuery(), ct);
    }
}
