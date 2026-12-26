using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

/// <summary>
/// SRE diagnostic query computing a user's effective landing destination and candidate role trace.
/// </summary>
public sealed record GetUserEffectiveLandingQuery(
    string UserId,
    string? TenantContextId = null,
    string? WorkspaceKey = null
) : IQuery<Result<EffectiveLandingDiagnosticResponse>>;
