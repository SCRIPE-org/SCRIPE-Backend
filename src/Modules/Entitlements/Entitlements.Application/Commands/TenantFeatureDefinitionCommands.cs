using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// TENANT FEATURE DEFINITION COMMANDS
// ──────────────────────────────────────────────────────────────────

/// <summary>Create a new tenant feature definition in the catalog.</summary>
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
) : IRequest<Result<string>>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}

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
) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}

/// <summary>
/// Delete a tenant feature definition.
/// Blocked if any TenantPlanFeature records reference it.
/// </summary>
public sealed record DeleteTenantFeatureDefinitionCommand(string Id, string TenantId)
    : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
}
