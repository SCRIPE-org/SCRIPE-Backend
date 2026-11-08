using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handler for <see cref="GetAccountPreferencesQuery"/>.
/// </summary>
public sealed class GetAccountPreferencesQueryHandler
    : IRequestHandler<GetAccountPreferencesQuery, Result<AccountPreferencesSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountPreferencesQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountPreferencesSliceDto>> Handle(
        GetAccountPreferencesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountPreferencesSliceDto(
            pref.SchemaVersion,
            pref.ThemeMode,
            pref.AccentHue,
            pref.InterfaceDensity,
            pref.PrivacyBlurEnabled,
            pref.LaunchpadHotkeysJson,
            pref.SavedPresetsJson
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountAccessibilityQuery"/>.
/// </summary>
public sealed class GetAccountAccessibilityQueryHandler
    : IRequestHandler<GetAccountAccessibilityQuery, Result<AccountAccessibilitySliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountAccessibilityQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountAccessibilitySliceDto>> Handle(
        GetAccountAccessibilityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountAccessibilitySliceDto(
            pref.SunlightModeEnabled,
            pref.ColorBlindMode,
            pref.ReducedMotionEnabled,
            pref.AriaVerbosity,
            pref.TypographyScale,
            pref.LanguageCode,
            pref.OperatingTimezone,
            pref.NumeralSystem,
            pref.CalendarSystem,
            pref.FirstDayOfWeek,
            pref.TelemetryUnitSystem
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountAiCopilotQuery"/>.
/// </summary>
public sealed class GetAccountAiCopilotQueryHandler
    : IRequestHandler<GetAccountAiCopilotQuery, Result<AccountAiCopilotSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountAiCopilotQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountAiCopilotSliceDto>> Handle(
        GetAccountAiCopilotQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);
        var sec = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, admin?.TenantId, ct);

        var directives = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(pref.AiCopilotPersonaJson);
            if (doc.RootElement.TryGetProperty("directives", out var dirArr) && dirArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in dirArr.EnumerateArray())
                {
                    if (item.GetString() is { Length: > 0 } s)
                    {
                        directives.Add(s);
                    }
                }
            }
        }
        catch
        {
            // Ignore malformed JSON
        }

        return new AccountAiCopilotSliceDto(
            pref.AiCopilotPersonaJson,
            sec.AiTelemetryConsentEnabled,
            directives
        );
    }
}

/// <summary>
/// Handler for <see cref="GetAccountNotificationsQuery"/>.
/// </summary>
public sealed class GetAccountNotificationsQueryHandler
    : IRequestHandler<GetAccountNotificationsQuery, Result<AccountNotificationsSliceDto>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public GetAccountNotificationsQueryHandler(
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<AccountNotificationsSliceDto>> Handle(
        GetAccountNotificationsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, admin?.TenantId, ct);

        return new AccountNotificationsSliceDto(pref.NotificationMatrixJson);
    }
}
