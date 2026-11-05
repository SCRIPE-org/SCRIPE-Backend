using Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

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
