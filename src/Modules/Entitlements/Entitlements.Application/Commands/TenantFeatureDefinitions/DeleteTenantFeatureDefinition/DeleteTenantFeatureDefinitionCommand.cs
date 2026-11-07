using Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;

/// <summary>
/// Delete a tenant feature definition.
/// Blocked if any TenantPlanFeature records reference it.
/// </summary>
public sealed record DeleteTenantFeatureDefinitionCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}
