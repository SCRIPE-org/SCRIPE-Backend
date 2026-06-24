using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

public sealed record DeleteRetentionPolicyCommand(Guid TenantId, Guid PolicyId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
}
