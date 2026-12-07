using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Analytics.GetLtvByEdition;

/// <summary>
/// Get LTV prediction by edition.
/// </summary>
public sealed record GetLtvByEditionQuery(Guid? TenantId) : IQuery<Result<LtvAnalysisResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.view";
}
