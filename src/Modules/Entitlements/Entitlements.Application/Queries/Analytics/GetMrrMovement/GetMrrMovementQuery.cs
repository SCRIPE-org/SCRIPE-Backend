using Entitlements.Application.Queries.Analytics.GetMrrMovement;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Analytics.GetMrrMovement;

/// <summary>
/// Get MRR movement waterfall by month.
/// </summary>
public sealed record GetMrrMovementQuery(
    DateTime? From,
    DateTime? To,
    Guid? TenantId
) : IQuery<Result<MrrMovementResponse>>;
