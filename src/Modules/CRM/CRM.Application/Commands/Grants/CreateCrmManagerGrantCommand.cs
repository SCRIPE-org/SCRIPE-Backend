using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Grants;

namespace CRM.Application.Commands.Grants;

/// <summary>
/// Creates a tenant-scoped CRM Manager Grant (Team, OwnerUser, or Record share).
/// </summary>
public sealed record CreateCrmManagerGrantCommand(
    string ManagerUserId,
    string ScopeKind,
    string? TargetTeamId = null,
    string? TargetOwnerUserId = null,
    string? TargetEntityType = null,
    string? TargetEntityId = null,
    DateTime? ExpiresAtUtc = null,
    string? IdempotencyKey = null
) : ICommand<CrmManagerGrantDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.ManagerGrants.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
