using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// SRE diagnostic query computing an administrator's effective landing destination and candidate role trace.
/// </summary>
public sealed record GetUserEffectiveLandingQuery(
    string AdminId,
    string? TenantContextId = null,
    string? WorkspaceKey = null
) : IQuery<Result<EffectiveLandingDiagnosticResponse>>;
