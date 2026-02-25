using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

/// <summary>Create a new permission bundle.</summary>
public sealed record CreateBundleCommand(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    List<PermissionRuleRequest>? PermissionRules,
    List<FeatureRuleRequest>? FeatureRules
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Bundles:"];
}

/// <summary>Update a bundle's metadata and rules.</summary>
public sealed record UpdateBundleCommand(
    string Id,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    List<PermissionRuleRequest>? PermissionRules,
    List<FeatureRuleRequest>? FeatureRules
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Bundles:"];
}

/// <summary>Soft-delete a bundle.</summary>
public sealed record DeleteBundleCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Bundles:"];
}
