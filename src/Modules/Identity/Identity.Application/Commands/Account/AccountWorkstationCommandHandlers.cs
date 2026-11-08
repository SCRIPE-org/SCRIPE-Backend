using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handler for <see cref="UpdateAccountPreferencesCommand"/>.
/// </summary>
public sealed class UpdateAccountPreferencesCommandHandler
    : IRequestHandler<UpdateAccountPreferencesCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountPreferencesCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountPreferencesCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(_currentUser.Id.Value, _currentUser.TenantId, ct);
        var p = request.Payload;

        if (!string.IsNullOrWhiteSpace(p.ThemeMode)) pref.ThemeMode = p.ThemeMode;
        if (!string.IsNullOrWhiteSpace(p.AccentHue)) pref.AccentHue = p.AccentHue;
        if (!string.IsNullOrWhiteSpace(p.InterfaceDensity)) pref.InterfaceDensity = p.InterfaceDensity;
        if (p.PrivacyBlurEnabled.HasValue) pref.PrivacyBlurEnabled = p.PrivacyBlurEnabled.Value;
        if (!string.IsNullOrWhiteSpace(p.LaunchpadHotkeysJson)) pref.LaunchpadHotkeysJson = p.LaunchpadHotkeysJson;
        if (!string.IsNullOrWhiteSpace(p.SavedPresetsJson)) pref.SavedPresetsJson = p.SavedPresetsJson;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for <see cref="UpdateAccountAccessibilityCommand"/>.
/// </summary>
public sealed class UpdateAccountAccessibilityCommandHandler
    : IRequestHandler<UpdateAccountAccessibilityCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountAccessibilityCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountAccessibilityCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(_currentUser.Id.Value, _currentUser.TenantId, ct);
        var p = request.Payload;

        if (p.SunlightModeEnabled.HasValue) pref.SunlightModeEnabled = p.SunlightModeEnabled.Value;
        if (!string.IsNullOrWhiteSpace(p.ColorBlindMode)) pref.ColorBlindMode = p.ColorBlindMode;
        if (p.ReducedMotionEnabled.HasValue) pref.ReducedMotionEnabled = p.ReducedMotionEnabled.Value;
        if (!string.IsNullOrWhiteSpace(p.AriaVerbosity)) pref.AriaVerbosity = p.AriaVerbosity;
        if (p.TypographyScale.HasValue) pref.TypographyScale = Math.Clamp(p.TypographyScale.Value, 85, 135);
        if (!string.IsNullOrWhiteSpace(p.LanguageCode)) pref.LanguageCode = p.LanguageCode;
        if (!string.IsNullOrWhiteSpace(p.OperatingTimezone)) pref.OperatingTimezone = p.OperatingTimezone;
        if (!string.IsNullOrWhiteSpace(p.NumeralSystem)) pref.NumeralSystem = p.NumeralSystem;
        if (!string.IsNullOrWhiteSpace(p.CalendarSystem)) pref.CalendarSystem = p.CalendarSystem;
        if (!string.IsNullOrWhiteSpace(p.FirstDayOfWeek)) pref.FirstDayOfWeek = p.FirstDayOfWeek;
        if (!string.IsNullOrWhiteSpace(p.TelemetryUnitSystem)) pref.TelemetryUnitSystem = p.TelemetryUnitSystem;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for <see cref="UpdateAccountAiCopilotCommand"/>.
/// </summary>
public sealed class UpdateAccountAiCopilotCommandHandler
    : IRequestHandler<UpdateAccountAiCopilotCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountAiCopilotCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountAiCopilotCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(_currentUser.Id.Value, _currentUser.TenantId, ct);
        if (!string.IsNullOrWhiteSpace(request.Payload.AiCopilotPersonaJson))
        {
            pref.AiCopilotPersonaJson = request.Payload.AiCopilotPersonaJson;
        }

        if (request.Payload.AiTelemetryConsentEnabled.HasValue)
        {
            var sec = await _sovereignRepository.GetOrCreateSecurityProfileAsync(_currentUser.Id.Value, _currentUser.TenantId, ct);
            sec.AiTelemetryConsentEnabled = request.Payload.AiTelemetryConsentEnabled.Value;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for <see cref="UpdateAccountNotificationsCommand"/>.
/// </summary>
public sealed class UpdateAccountNotificationsCommandHandler
    : IRequestHandler<UpdateAccountNotificationsCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateAccountNotificationsCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateAccountNotificationsCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(_currentUser.Id.Value, _currentUser.TenantId, ct);
        if (!string.IsNullOrWhiteSpace(request.Payload.NotificationMatrixJson))
        {
            pref.NotificationMatrixJson = request.Payload.NotificationMatrixJson;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
