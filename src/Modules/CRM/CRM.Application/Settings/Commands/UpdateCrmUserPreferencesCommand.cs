using AstraFlow.Mediator;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Settings.Commands;

/// <summary>
/// Command to update per-user CRM workspace preference overrides (personal currency override, default view mode, pipeline, density, notifications).
/// </summary>
public sealed record UpdateCrmUserPreferencesCommand(
    string? OverrideCurrencyCode,
    string DefaultDealViewMode,
    string DefaultPipelineCode = "default",
    string CardDensity = "Comfortable",
    bool? AutoConvertAmountsOverride = null,
    bool? ShowDualCurrencyBadgesOverride = null,
    bool DailyDigestEnabled = true,
    bool StageMoveNotificationsEnabled = true,
    string? ExpectedRowVersion = null
) : IRequest<Result<CrmSettingsResponseDto>>;
