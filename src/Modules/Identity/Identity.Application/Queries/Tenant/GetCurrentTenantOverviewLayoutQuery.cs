using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Retrieves the governed Tenant Command Center (<c>/overview</c>) widget layout for the active tenant
/// with zero database writes.
/// </summary>
public sealed record GetCurrentTenantOverviewLayoutQuery()
    : IQuery<Result<TenantOverviewLayoutDto>>,
        IRequireFeature
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";
}
