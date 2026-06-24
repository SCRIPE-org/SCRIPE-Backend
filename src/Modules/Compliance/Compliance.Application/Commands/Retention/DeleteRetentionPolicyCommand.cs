using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command to delete retention policy.
/// </summary>
public sealed record DeleteRetentionPolicyCommand(Guid TenantId, Guid PolicyId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
}
