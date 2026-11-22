using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;

namespace Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;

/// <summary>
/// Get all published public plans for a tenant identified by their unique code.
/// Anonymous — no auth required. Used by tenant client apps (storefronts).
/// </summary>
public sealed record GetPublicTenantPlansQuery(string TenantCode, string Language = "en")
    : IQuery<Result<PublicTenantPlansPageResponse>>;
