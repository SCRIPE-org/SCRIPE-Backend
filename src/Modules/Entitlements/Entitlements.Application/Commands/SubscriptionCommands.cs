using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands;

/// <summary>Assign an edition to a tenant.</summary>
public sealed record AssignEditionCommand(
    string TenantId,
    string EditionId,
    SubscriptionType Type,
    DateTime? EndDate
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string RequiredFeatureName => "Entitlements.Subscriptions.Enabled";
}

/// <summary>Change a tenant's base edition to a different one.</summary>
public sealed record ChangeEditionCommand(string TenantId, string NewEditionId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Revoke (cancel) a subscription.</summary>
public sealed record RevokeSubscriptionCommand(string SubscriptionId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}
