using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
/// Handler for ExportAnalyticsCommand — generate CSV/Excel/PDF export of analytics data.
/// Follows the established SubscriptionExportQueryHandler pattern.
/// </summary>
public sealed class ExportAnalyticsCommandHandler
    : ICommandHandler<ExportAnalyticsCommand, byte[]>
{
    private readonly IAnalyticsSnapshotRepository _snapshotRepo;
    private readonly IAnalyticsExportService _exportService;
    private readonly ICurrentUser _currentUser;

    public ExportAnalyticsCommandHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IAnalyticsExportService exportService,
        ICurrentUser currentUser)
    {
        _snapshotRepo = snapshotRepo;
        _exportService = exportService;
        _currentUser = currentUser;
    }

    public async Task<Result<byte[]>> Handle(
        ExportAnalyticsCommand request, CancellationToken ct)
    {
        var format = (request.Format ?? "csv").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "xlsx" or "pdf"))
            return Result.Failure<byte[]>(
                new Error("Export.InvalidFormat", "Format must be 'csv', 'excel', 'xlsx', or 'pdf'."));

        // Date range defaults (last 12 months)
        var to = request.To ?? DateTime.UtcNow;
        var from = request.From ?? to.AddMonths(-12);

        // Fetch snapshots
        var snapshots = request.TenantId.HasValue
            ? await _snapshotRepo.GetByTenantAsync(request.TenantId.Value, from, to, ct)
            : await _snapshotRepo.GetPlatformAggregatesAsync(from, to, ct);

        // Build overview KPIs from latest snapshot
        var latest = snapshots.OrderByDescending(s => s.Month).FirstOrDefault();

        var exportData = new AnalyticsExportData
        {
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username ?? "System",
            Currency = latest?.Currency ?? "USD",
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
        };

        // Include optional sections
        if (request.IncludeMrrMovement)
        {
            exportData.MrrMovements = snapshots
                .OrderBy(s => s.Month)
                .Select(s => new MrrMovementPoint(
                    s.Month, s.MrrStart, s.MrrEnd, s.MrrNew, s.MrrExpansion,
                    s.MrrContraction, s.MrrChurn, s.MrrReactivation,
                    s.MrrEnd - s.MrrStart))
                .ToList();
        }

        if (request.IncludeHealth)
        {
            // Build health summary from latest snapshot per tenant
            var allSnapshots = await _snapshotRepo.GetPlatformAggregatesAsync(
                to.AddMonths(-1), to, ct);
            exportData.HealthScores = allSnapshots
                .Where(s => s.TenantId != Guid.Empty)
                .Select(s => new TenantHealthScoreResponse
                {
                    TenantId = s.TenantId,
                    TenantName = $"Tenant-{s.TenantId.ToString()[..8]}",
                    HealthScore = 0, // Populated by health job
                    CurrentMrr = s.MrrEnd,
                    ActiveSubscriptions = s.ActiveSubscriptions,
                    ActiveUserCount = s.ActiveUserCount,
                    TotalUserCount = s.TotalUserCount,
                    AdminLoginCount = s.AdminLoginCount,
                    Currency = s.Currency,
                })
                .ToList();
        }


        return format switch
        {
            "excel" or "xlsx" => Result.Success(
                await _exportService.GenerateExcelAsync(exportData, ct)),
            "pdf" => Result.Success(
                await _exportService.GeneratePdfAsync(exportData, ct)),
            _ => Result.Success(
                await _exportService.GenerateCsvAsync(exportData, ct)),
        };
    }
}

/// <summary>
/// Handler for GenerateAnalyticsReportCommand — on-demand PDF report with all sections.
/// </summary>
public sealed class GenerateAnalyticsReportCommandHandler
    : ICommandHandler<GenerateAnalyticsReportCommand, byte[]>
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
