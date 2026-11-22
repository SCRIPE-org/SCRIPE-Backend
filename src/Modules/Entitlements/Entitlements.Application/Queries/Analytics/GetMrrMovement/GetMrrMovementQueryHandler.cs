using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetMrrMovement;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetMrrMovement;

/// <summary>
/// Handler for GetMrrMovementQuery — MRR waterfall by month.
/// </summary>
public sealed class GetMrrMovementQueryHandler
    : IRequestHandler<GetMrrMovementQuery, Result<MrrMovementResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IPermissionChecker _permissionChecker;

    public GetMrrMovementQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IPermissionChecker permissionChecker
    )
    {
        _snapshotRepo = snapshotRepo;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<MrrMovementResponse>> Handle(
        GetMrrMovementQuery request,
        CancellationToken ct
    )
    {
        // Ownership gate — see SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (request.TenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(request.TenantId.Value, ct))
                return Result.Failure<MrrMovementResponse>(Error.NotFound("Tenant not found."));
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<MrrMovementResponse>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var now = DateTime.UtcNow;
        var from = request.From ?? now.AddMonths(-12);
        var to = request.To ?? now;
        var tenantId = request.TenantId ?? Guid.Empty;

        var snapshots = await _snapshotRepo.GetByTenantAsync(tenantId, from, to, ct);

        var movements = snapshots
            .Select(s => new MrrMovementPoint(
                s.Month,
                s.MrrStart,
                s.MrrEnd,
                s.MrrNew,
                s.MrrExpansion,
                s.MrrContraction,
                s.MrrChurn,
                s.MrrReactivation,
                s.MrrEnd - s.MrrStart
            ))
            .ToList();

        return Result.Success<MrrMovementResponse>(
            new MrrMovementResponse
            {
                Movements = movements,
                TotalNewMrr = snapshots.Sum(s => s.MrrNew),
                TotalExpansionMrr = snapshots.Sum(s => s.MrrExpansion),
                TotalContractionMrr = snapshots.Sum(s => s.MrrContraction),
                TotalChurnMrr = snapshots.Sum(s => s.MrrChurn),
                TotalReactivationMrr = snapshots.Sum(s => s.MrrReactivation),
                NetMrrChange = snapshots.Sum(s => s.MrrEnd - s.MrrStart),
                Currency = "USD",
            }
        );
    }
}
