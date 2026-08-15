using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Caching;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command payload record used to execute state changes for update retention policy command.
/// Contains fields such as TenantId, PolicyId, RetentionDays, ExpiryAction.
/// </summary>
public sealed record UpdateRetentionPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
    public string RequiredFeatureName => "Compliance.Enabled";
}
