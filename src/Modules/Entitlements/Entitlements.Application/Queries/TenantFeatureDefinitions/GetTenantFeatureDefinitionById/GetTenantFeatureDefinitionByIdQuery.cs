using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;

/// <summary>Get full feature definition detail by ID.</summary>
/// <summary>
/// Represents the GetTenantFeatureDefinitionByIdQuery type.
/// </summary>
public sealed record GetTenantFeatureDefinitionByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantFeatureDefinitionResponse>>;
