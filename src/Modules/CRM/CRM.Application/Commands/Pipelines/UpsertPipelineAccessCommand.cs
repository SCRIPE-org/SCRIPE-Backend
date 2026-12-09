using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Grants or updates a user or team's ACL entry on a CRM pipeline.
/// </summary>
public sealed record UpsertPipelineAccessCommand(
    string PipelineIdOrCode,
    string PrincipalKind,
    string PrincipalId,
    string AccessLevel,
    DateTime? ExpiresAtUtc = null,
    string? IdempotencyKey = null
) : ICommand<CrmPipelineAccessDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
