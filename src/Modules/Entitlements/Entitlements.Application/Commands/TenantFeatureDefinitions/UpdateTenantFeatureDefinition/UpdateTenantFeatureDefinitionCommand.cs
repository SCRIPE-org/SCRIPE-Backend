using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;

/// <summary>Update an existing tenant feature definition.</summary>
/// <remarks>
/// FLS write-path Tier 2: implements <see cref="IHasRestrictableFields"/> for resource
/// "tenantfeaturedefinitions". <c>DisplayNameEn</c>, <c>DisplayNameAr</c>, and <c>Description</c>
/// are nullable and assigned unconditionally by
/// <c>UpdateTenantFeatureDefinitionCommandHandler</c> (no <c>!= null</c> guard) -- an omitted
/// (null) restricted value therefore still clears the persisted field once any OTHER field on
/// this command is legitimately updated. Accepted limitation, same trade-off already shipped on
/// <c>UpdateAdminCommandHandler</c> and Wave 1's PartyKernel/Hrms commands; not a bug to fix here.
/// </remarks>
/// <summary>
/// Represents the UpdateTenantFeatureDefinitionCommand type.
/// </summary>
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
) : ICommand, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["TenantFeatureDefinitions:"];
    public string RestrictableResource => "tenantfeaturedefinitions";
}
