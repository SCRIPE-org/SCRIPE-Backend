using Entitlements.Application.Queries.Analytics.GetTenantHealthById;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetTenantHealthById;

/// <summary>
/// Get detailed health breakdown for a single tenant.
/// </summary>
public sealed record GetTenantHealthByIdQuery(
    Guid TenantId
) : IQuery<Result<TenantHealthScoreResponse>>;
