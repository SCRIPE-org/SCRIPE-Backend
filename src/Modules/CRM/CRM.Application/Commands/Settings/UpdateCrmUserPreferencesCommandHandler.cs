using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using CRM.Application.DTOs.Settings;
using CRM.Application.Queries.Settings;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// Handler for UpdateCrmUserPreferencesCommand. Persists per-user CRM preference overrides.
/// </summary>
public sealed class UpdateCrmUserPreferencesCommandHandler
    : IRequestHandler<UpdateCrmUserPreferencesCommand, Result<CrmSettingsResponseDto>>
{
    private static readonly HashSet<string> SupportedCurrencies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SAR",
        "EGP",
        "USD",
        "EUR",
        "AED",
        "GBP",
        "KWD",
        "QAR",
        "BHD",
        "OMR",
    };

    private readonly ICrmSettingsRepository _settingsRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyExchangeService? _currencyExchangeService;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;

    /// <summary>
    /// Initializes a new instance of UpdateCrmUserPreferencesCommandHandler.
    /// </summary>
    public UpdateCrmUserPreferencesCommandHandler(
        ICrmSettingsRepository settingsRepository,
        ICurrentUser currentUser,
        ICurrencyExchangeService? currencyExchangeService = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
    {
        _settingsRepository = settingsRepository;
        _currentUser = currentUser;
        _currencyExchangeService = currencyExchangeService;
        _capabilityResolver = capabilityResolver;
    }

    /// <summary>
    /// Validates and persists updates to the current user's CRM workspace preferences.
    /// </summary>
    public async Task<Result<CrmSettingsResponseDto>> Handle(
        UpdateCrmUserPreferencesCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var userId = _currentUser.Id;
        if (!userId.HasValue || userId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Personal CRM workspace preferences cannot be modified while impersonating another user."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.overview.read")
            && !_currentUser.HasPermission("crm.settings.manage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.overview.read."
            );
        }

        string? normalizedOverrideCurrency = null;
        if (
            !string.IsNullOrWhiteSpace(request.OverrideCurrencyCode)
            && !string.Equals(
                request.OverrideCurrencyCode.Trim(),
                "INHERIT",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var candidate = request.OverrideCurrencyCode.Trim().ToUpperInvariant();
            if (!SupportedCurrencies.Contains(candidate))
            {
                return Error.Validation(
                    "CRM_INVALID_OVERRIDE_CURRENCY",
                    $"Unsupported currency code '{candidate}'."
                );
            }

            normalizedOverrideCurrency = candidate;
        }

        var viewMode =
            string.Equals(request.DefaultDealViewMode, "Table", StringComparison.OrdinalIgnoreCase)
                ? "Table"
            : string.Equals(
                request.DefaultDealViewMode,
                "SplitPane",
                StringComparison.OrdinalIgnoreCase
            )
                ? "SplitPane"
            : "Kanban";

        var cardDensity = string.Equals(
            request.CardDensity,
            "Compact",
            StringComparison.OrdinalIgnoreCase
        )
            ? "Compact"
            : "Comfortable";

        var tenantSettings = await _settingsRepository.GetOrCreateTenantSettingsAsync(
            tenantId.Value,
            ct
        );
        if (!tenantSettings.AllowUserCurrencyOverride && normalizedOverrideCurrency is not null)
        {
            return Error.Forbidden(
                "CRM_CURRENCY_OVERRIDE_LOCKED",
                "Personal display currency override is locked by the tenant administrator."
            );
        }

        var userPrefs = await _settingsRepository.GetOrCreateUserPreferencesAsync(
            tenantId.Value,
            userId.Value,
            ct
        );
        if (
            !string.IsNullOrWhiteSpace(request.ExpectedRowVersion)
            && userPrefs.RowVersion is { Length: > 0 }
        )
        {
            var currentRowVersion = Convert.ToBase64String(userPrefs.RowVersion);
            if (
                !string.Equals(
                    currentRowVersion,
                    request.ExpectedRowVersion.Trim(),
                    StringComparison.Ordinal
                )
            )
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "Your user preferences were modified in another session. Please reload and try again."
                );
            }
        }

        userPrefs.OverrideCurrencyCode = tenantSettings.AllowUserCurrencyOverride
            ? normalizedOverrideCurrency
            : null;
        userPrefs.DefaultDealViewMode = viewMode;
        userPrefs.DefaultPipelineCode = string.IsNullOrWhiteSpace(request.DefaultPipelineCode)
            ? "default"
            : request.DefaultPipelineCode.Trim();
        userPrefs.CardDensity = cardDensity;
        userPrefs.AutoConvertAmountsOverride = request.AutoConvertAmountsOverride;
        userPrefs.ShowDualCurrencyBadgesOverride = request.ShowDualCurrencyBadgesOverride;
        userPrefs.DailyDigestEnabled = request.DailyDigestEnabled;
        userPrefs.StageMoveNotificationsEnabled = request.StageMoveNotificationsEnabled;

        await _settingsRepository.UpdateUserPreferencesAsync(userPrefs, ct);

        return await GetCrmSettingsQueryHandler.BuildResponseAsync(
            tenantSettings,
            userPrefs,
            _currencyExchangeService,
            _capabilityResolver,
            tenantId.Value,
            ct
        );
    }
}
