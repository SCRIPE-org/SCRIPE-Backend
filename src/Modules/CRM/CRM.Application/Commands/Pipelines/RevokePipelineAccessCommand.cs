using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Revokes an active ACL entry on a CRM pipeline.
/// </summary>
public sealed record RevokePipelineAccessCommand(
    string PipelineIdOrCode,
    string AccessEntryId,
    string? IdempotencyKey = null
) : ICommand<bool>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
