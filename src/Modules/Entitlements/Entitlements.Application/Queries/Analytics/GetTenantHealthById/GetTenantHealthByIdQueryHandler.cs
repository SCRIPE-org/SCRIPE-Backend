using Entitlements.Application.Queries.Analytics.GetTenantHealthById;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetTenantHealthById;

/// <summary>
/// Handler for GetTenantHealthByIdQuery — detailed health breakdown for a single tenant.
/// </summary>
public sealed class GetTenantHealthByIdQueryHandler
    : IRequestHandler<GetTenantHealthByIdQuery, Result<TenantHealthScoreResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ITenantInfoResolver _tenantInfo;
    private readonly IIdEncryptionService _idEncryption;

    public GetTenantHealthByIdQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ITenantInfoResolver tenantInfo,
        IIdEncryptionService idEncryption)
    {
        _snapshotRepo = snapshotRepo;
        _tenantInfo = tenantInfo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<TenantHealthScoreResponse>> Handle(
        GetTenantHealthByIdQuery request, CancellationToken ct)
    {
        var snapshot = await _snapshotRepo.GetLatestForTenantAsync(request.TenantId, ct);
        if (snapshot == null)
            return Result.Failure<TenantHealthScoreResponse>(Error.NotFound("No analytics data found for this tenant."));

        var info = await _tenantInfo.GetByIdAsync(request.TenantId, ct);
        var scoreChange = snapshot.HealthScore - snapshot.PreviousHealthScore;

        return Result.Success<TenantHealthScoreResponse>(new TenantHealthScoreResponse
        {
            TenantId = _idEncryption.Encrypt(snapshot.TenantId),
            TenantName = info?.Name ?? "Unknown",
            TenantCode = info?.Code ?? "",
            HealthScore = snapshot.HealthScore,
            PreviousHealthScore = snapshot.PreviousHealthScore,
            ScoreChange = scoreChange,
            RiskLevel = snapshot.HealthScore >= 80 ? "Healthy" : snapshot.HealthScore >= 40 ? "Moderate" : "AtRisk",
            CurrentMrr = snapshot.MrrEnd,
            ActiveSubscriptions = snapshot.ActiveSubscriptions,
            AdminLoginCount = snapshot.AdminLoginCount,
            ActiveUserCount = snapshot.ActiveUserCount,
            TotalUserCount = snapshot.TotalUserCount,
            Currency = snapshot.Currency,
        });
    }
}
