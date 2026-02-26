using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

/// <summary>Create a new edition with optional initial feature values.</summary>
public sealed record CreateEditionCommand(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    List<SetEditionFeatureRequest>? Features
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
}

/// <summary>Update an existing edition's metadata.</summary>
public sealed record UpdateEditionCommand(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
}

/// <summary>Set a feature value on an edition (add or update).</summary>
public sealed record SetEditionFeatureCommand(string EditionId, string FeatureId, string Value)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
}

/// <summary>Remove a feature value from an edition.</summary>
public sealed record RemoveEditionFeatureCommand(string EditionId, string FeatureId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
}

/// <summary>Delete an edition (soft delete).</summary>
public sealed record DeleteEditionCommand(string Id) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
}

/// <summary>Attach a bundle to an edition.</summary>
public sealed record AttachBundleToEditionCommand(string EditionId, string BundleId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
}

/// <summary>Detach a bundle from an edition.</summary>
public sealed record DetachBundleFromEditionCommand(string EditionId, string BundleId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
}
