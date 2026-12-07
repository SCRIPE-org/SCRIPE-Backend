using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetEligibleTenantsForConnect;

/// <summary>
/// Get tenants eligible for Stripe Connect onboarding (excludes the System/root tenant).
/// Used by the platform admin UI to populate the tenant picker when creating a Connect account.
/// </summary>
public sealed record GetEligibleTenantsForConnectQuery(string? Search = null)
    : IQuery<Result<IReadOnlyList<EligibleTenantItem>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.view";
}
