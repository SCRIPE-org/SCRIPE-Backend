using Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Queries.TenantPlans.GetPublicTenantPlans;

/// <summary>
/// Get all published public plans for a tenant identified by their unique code.
/// Anonymous — no auth required. Used by tenant client apps (storefronts).
/// </summary>
public sealed record GetPublicTenantPlansQuery(string TenantCode, string Language = "en")
    : IQuery<Result<PublicTenantPlansPageResponse>>;
