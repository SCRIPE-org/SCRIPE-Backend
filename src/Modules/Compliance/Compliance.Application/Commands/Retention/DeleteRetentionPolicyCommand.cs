using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command payload record used to execute state changes for delete retention policy command.
/// Contains fields such as TenantId.
/// </summary>
public sealed record DeleteRetentionPolicyCommand(Guid TenantId, Guid PolicyId)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
