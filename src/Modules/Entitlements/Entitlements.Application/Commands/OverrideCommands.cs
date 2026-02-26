using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Messaging;

namespace Entitlements.Application.Commands;

/// <summary>Set (add or update) a feature override for a tenant.</summary>
public sealed record SetFeatureOverrideCommand(
    string TenantId,
    string FeatureId,
    string Value,
    string? Reason
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string RequiredFeatureName => "Entitlements.TenantOverrides.Enabled";
}

/// <summary>Remove a feature override for a tenant.</summary>
public sealed record RemoveFeatureOverrideCommand(string TenantId, string FeatureId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
}
