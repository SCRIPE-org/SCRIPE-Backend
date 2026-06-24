using Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;

/// <summary>Update an existing tenant feature definition.</summary>
public sealed record UpdateTenantFeatureDefinitionCommand(
    string Id,
    string TenantId,
    string Key,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Category,
    string? Description,
    int SortOrder,
    bool IsActive
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}
