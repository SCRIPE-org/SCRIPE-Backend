using Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;

/// <summary>
/// Delete a tenant feature definition.
/// Blocked if any TenantPlanFeature records reference it.
/// </summary>
public sealed record DeleteTenantFeatureDefinitionCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}
