using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetTenantHealthScores;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GetTenantHealthScores;

/// <summary>
/// Handler for GetTenantHealthScoresQuery — paginated tenant health scores.
/// </summary>
public sealed class GetTenantHealthScoresQueryHandler
    : IRequestHandler<GetTenantHealthScoresQuery, Result<TenantHealthScoresPagedResponse>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly ITenantInfoResolver _tenantInfo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker _permissionChecker;

    public GetTenantHealthScoresQueryHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        ITenantInfoResolver tenantInfo,
        IIdEncryptionService idEncryption,
        IPermissionChecker permissionChecker
    )
    {
        _snapshotRepo = snapshotRepo;
        _tenantInfo = tenantInfo;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
    }

    public async Task<Result<TenantHealthScoresPagedResponse>> Handle(
        GetTenantHealthScoresQuery request,
        CancellationToken ct
    )
    {
        // This query has no tenant-scoping option at all — a ranked list across every tenant
        // is inherently platform-wide. Platform-admin only. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<TenantHealthScoresPagedResponse>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

        var pageSize = Math.Min(request.PageSize, 100);
        var internalIds = await _tenantInfo.GetInternalTenantIdsAsync(ct);

        var (rawItems, totalCount) = await _snapshotRepo.GetLatestSnapshotsPagedAsync(
            request.Page,
            pageSize,
            request.SortBy,
            request.SortDesc,
            request.MinHealthScore,
            request.MaxHealthScore,
            ct
        );

        var items = rawItems.Where(s => !internalIds.Contains(s.TenantId)).ToList();

        if (items.Count == 0)
        {
            return Result.Success<TenantHealthScoresPagedResponse>(
                new TenantHealthScoresPagedResponse
                {
                    Items = Array.Empty<TenantHealthScoreResponse>(),
                    TotalCount = 0,
                    PageNumber = request.Page,
                    PageSize = pageSize,
                }
            );
        }

        // Batch resolve tenant names
        var tenantIds = items.Select(s => s.TenantId).Distinct();
        var tenantInfoMap =
            await _tenantInfo.GetByIdsAsync(tenantIds, ct)
            ?? new Dictionary<Guid, TenantBasicInfo>();

        var responses = items
            .Select(s =>
            {
                var info = tenantInfoMap.GetValueOrDefault(s.TenantId);
                var scoreChange = s.HealthScore - s.PreviousHealthScore;
                return new TenantHealthScoreResponse
                {
                    TenantId = _idEncryption.Encrypt(s.TenantId),
                    TenantName = info?.Name ?? "Unknown",
                    TenantCode = info?.Code ?? "",
                    HealthScore = s.HealthScore,
                    PreviousHealthScore = s.PreviousHealthScore,
                    ScoreChange = scoreChange,
                    RiskLevel =
                        s.HealthScore >= 80 ? "Healthy"
                        : s.HealthScore >= 40 ? "Moderate"
                        : "AtRisk",
                    CurrentMrr = s.MrrEnd,
                    ActiveSubscriptions = s.ActiveSubscriptions,
                    AdminLoginCount = s.AdminLoginCount,
                    ActiveUserCount = s.ActiveUserCount,
                    TotalUserCount = s.TotalUserCount,
                    Currency = s.Currency,
                };
            })
            .ToList();

        // Count by risk level from the full dataset (not just current page)
        var allLatest = await _snapshotRepo.GetLatestSnapshotsPagedAsync(
            1,
            int.MaxValue,
            null,
            false,
            null,
            null,
            ct
        );
        var allLatestCommercial = allLatest.Items
            .Where(s => !internalIds.Contains(s.TenantId))
            .ToList();
        var atRisk = allLatestCommercial.Count(s => s.HealthScore < 40);
        var moderate = allLatestCommercial.Count(s => s.HealthScore >= 40 && s.HealthScore < 80);
        var healthy = allLatestCommercial.Count(s => s.HealthScore >= 80);

        return Result.Success<TenantHealthScoresPagedResponse>(
            new TenantHealthScoresPagedResponse
            {
                Items = responses,
                TotalCount = items.Count < rawItems.Count ? allLatestCommercial.Count : totalCount,
                PageNumber = request.Page,
                PageSize = pageSize,
                AtRiskCount = atRisk,
                ModerateCount = moderate,
                HealthyCount = healthy,
            }
        );
    }
}
