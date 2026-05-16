using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

// ──────────────────────────────────────────────────────────────────
// TENANT FEATURE DEFINITION QUERIES
// ──────────────────────────────────────────────────────────────────

/// <summary>Get paginated list of feature definitions for a tenant.</summary>
public sealed record GetTenantFeatureDefinitionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Category = null
) : IRequest<Result<PagedResult<TenantFeatureDefinitionListResponse>>>;

/// <summary>Get full feature definition detail by ID.</summary>
public sealed record GetTenantFeatureDefinitionByIdQuery(string Id, string TenantId)
    : IRequest<Result<TenantFeatureDefinitionResponse>>;

/// <summary>Get all active feature definitions for dropdowns/pickers in plan builder.</summary>
public sealed record GetActiveTenantFeatureDefinitionsQuery(string TenantId)
    : IRequest<Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>>;
