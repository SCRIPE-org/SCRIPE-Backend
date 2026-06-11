using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;

/// <summary>
/// Handler for GenerateAnalyticsReportCommand — on-demand PDF report with all sections.
/// </summary>
public sealed class GenerateAnalyticsReportCommandHandler
    : IRequestHandler<GenerateAnalyticsReportCommand, Result<byte[]>>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IAnalyticsExportService _exportService;
    private readonly ICurrentUser _currentUser;

    public GenerateAnalyticsReportCommandHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IAnalyticsExportService exportService,
        ICurrentUser currentUser)
    {
        _snapshotRepo = snapshotRepo;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<byte[]>> Handle(
        GenerateAnalyticsReportCommand request, CancellationToken ct)
    {
        var to = request.To ?? DateTime.UtcNow;
        var from = request.From ?? to.AddMonths(-12);

        var snapshots = request.TenantId.HasValue
            ? await _snapshotRepo.GetByTenantAsync(request.TenantId.Value, from, to, ct)
            : await _snapshotRepo.GetPlatformAggregatesAsync(from, to, ct);

        var latest = snapshots.OrderByDescending(s => s.Month).FirstOrDefault();

        var exportData = new AnalyticsExportData
        {
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username ?? "System",
            Currency = request.Currency ?? latest?.Currency ?? "USD",
            PeriodFrom = from,
            PeriodTo = to,
            CurrentMrr = latest?.MrrEnd ?? 0,
            CurrentArr = (latest?.MrrEnd ?? 0) * 12,
            Arpu = latest?.Arpu ?? 0,
            ActiveSubscriptions = latest?.ActiveSubscriptions ?? 0,
            TrialSubscriptions = latest?.TrialSubscriptions ?? 0,
            TrialConversionRate = latest != null && latest.TrialSubscriptions > 0
                ? Math.Round((decimal)latest.TrialConversions / latest.TrialSubscriptions * 100, 1)
                : 0,
            ChurnRate = latest != null && latest.ActiveSubscriptions > 0
                ? Math.Round((decimal)latest.ChurnedSubscriptions / latest.ActiveSubscriptions * 100, 1)
                : 0,
            NetRevenueRetention = latest != null && latest.MrrStart > 0
                ? Math.Round((latest.MrrEnd - latest.MrrNew) / latest.MrrStart * 100, 1)
                : 100,
            // Always include all sections for a full report
            MrrMovements = snapshots
                .OrderBy(s => s.Month)
                .Select(s => new MrrMovementPoint(
                    s.Month, s.MrrStart, s.MrrEnd, s.MrrNew, s.MrrExpansion,
                    s.MrrContraction, s.MrrChurn, s.MrrReactivation,
                    s.MrrEnd - s.MrrStart))
                .ToList(),
        };

        return Result.Success(
            await _exportService.GeneratePdfAsync(exportData, ct));
    }
}
