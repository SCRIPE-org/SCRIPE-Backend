using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Retrieves the authoritative <see cref="VenueOperatorScopeMode"/> for the caller's active tenant
/// with zero database writes.
/// </summary>
public sealed record GetCurrentTenantVenueScopeModeQuery()
    : IQuery<Result<TenantVenueScopeModeDto>>,
        IRequireFeature
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";
}
