using Entitlements.Application.Queries.Overrides.GetTenantOverrides;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Overrides.GetTenantOverrides;

/// <summary>Get all feature overrides for a tenant.</summary>
/// <summary>
/// Represents the GetTenantOverridesQuery type.
/// </summary>
public sealed record GetTenantOverridesQuery(string TenantId)
    : IQuery<Result<List<FeatureOverrideResponse>>>;
