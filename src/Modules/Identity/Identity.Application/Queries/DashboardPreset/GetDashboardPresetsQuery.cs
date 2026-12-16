using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.DashboardPreset;

/// <summary>
/// Query to get all dashboard presets visible to the current tenant/admin.
/// </summary>
public sealed record GetDashboardPresetsQuery()
    : IQuery<Result<List<DashboardPresetListResponse>>>,
        IRequireFeature
{
    /// <summary>Feature key gating dashboard preset gallery operations for tenant editions.</summary>
    public string RequiredFeatureName => "Identity.DashboardBuilder.Presets.Enabled";
}
