using Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.TenantFeatureDefinitions.GetTenantFeatureDefinitionById;

/// <summary>Get full feature definition detail by ID.</summary>
public sealed record GetTenantFeatureDefinitionByIdQuery(string Id, string TenantId)
    : IQuery<Result<TenantFeatureDefinitionResponse>>;
