using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;

/// <summary>Create a new tenant feature definition in the catalog.</summary>
/// <summary>
/// Represents the CreateTenantFeatureDefinitionCommand type.
/// </summary>
public sealed record CreateTenantFeatureDefinitionCommand(
    string TenantId,
    string Key,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Category,
    string? Description,
    int SortOrder
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}
