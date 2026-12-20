using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CRM.Application.Commands.Grants;

/// <summary>
/// Revokes an active CRM Manager Grant.
/// </summary>
public sealed record RevokeCrmManagerGrantCommand(string GrantId, string? IdempotencyKey = null)
    : ICommand<bool>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.ManagerGrants.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
