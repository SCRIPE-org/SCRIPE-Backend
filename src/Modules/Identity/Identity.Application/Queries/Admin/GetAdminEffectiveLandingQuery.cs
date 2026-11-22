using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// SRE diagnostic query computing an administrator's effective landing destination and candidate role trace.
/// </summary>
public sealed record GetAdminEffectiveLandingQuery(
    string AdminId,
    string? TenantContextId = null,
    string? WorkspaceKey = null
) : IQuery<Result<EffectiveLandingDiagnosticResponse>>;
