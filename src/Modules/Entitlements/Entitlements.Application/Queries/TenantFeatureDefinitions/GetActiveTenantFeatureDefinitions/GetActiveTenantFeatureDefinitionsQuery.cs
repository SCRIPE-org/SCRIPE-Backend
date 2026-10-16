using Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetActiveTenantFeatureDefinitions;

/// <summary>Get all active feature definitions for dropdowns/pickers in plan builder.</summary>
/// <summary>
/// Represents the GetActiveTenantFeatureDefinitionsQuery type.
/// </summary>
public sealed record GetActiveTenantFeatureDefinitionsQuery(string TenantId)
    : IQuery<Result<IReadOnlyList<TenantFeatureDefinitionListResponse>>>;
