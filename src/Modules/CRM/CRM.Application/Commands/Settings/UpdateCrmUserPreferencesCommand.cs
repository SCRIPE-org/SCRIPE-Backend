using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Settings;

namespace CRM.Application.Commands.Settings;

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
    string? ExpectedRowVersion = null,
    string? IdempotencyKey = null
) : ICommand<CrmSettingsResponseDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
