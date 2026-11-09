using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;

/// <summary>Get all active feature definitions for dropdowns/pickers in plan builder.</summary>
/// <summary>
/// Represents the GetActiveTenantFeatureDefinitionsQuery type.
/// </summary>
public sealed record GetActiveTenantFeatureDefinitionsQuery(string TenantId)
    : IQuery<Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>>;
