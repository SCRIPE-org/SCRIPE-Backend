using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitions;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitions;

/// <summary>Get paginated list of feature definitions for a tenant.</summary>
/// <summary>
/// Represents the GetTenantFeatureDefinitionsQuery type.
/// </summary>
public sealed record GetTenantFeatureDefinitionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Category = null
) : IQuery<Result<PagedResult<TenantFeatureDefinitionListResponse>>>;
