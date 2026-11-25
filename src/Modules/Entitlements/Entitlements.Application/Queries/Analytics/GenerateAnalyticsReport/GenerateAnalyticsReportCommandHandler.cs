using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DTOs;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Entitlements.Application.Services;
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
    private readonly IPermissionChecker _permissionChecker;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GenerateAnalyticsReportCommandHandler(
        IAnalyticsSnapshotRepository snapshotRepo,
        IAnalyticsExportService exportService,
        ICurrentUser currentUser,
        IPermissionChecker permissionChecker,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _snapshotRepo = snapshotRepo;
        _exportService = exportService;
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<byte[]>> Handle(
        GenerateAnalyticsReportCommand request,
        CancellationToken ct
    )
    {
        // Ownership gate — see SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-2.
        if (request.TenantId.HasValue)
        {
            if (!await _permissionChecker.CanAccessTenantAsync(request.TenantId.Value, ct))
                return Result.Failure<byte[]>(Error.NotFound("Tenant not found."));
        }
        else if (_permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Result.Failure<byte[]>(
                Error.Forbidden(
                    "Analytics.PlatformWideForbidden",
                    "Platform-wide analytics require platform admin access."
                )
            );
        }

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
            TrialConversionRate =
                latest != null && latest.TrialSubscriptions > 0
                    ? Math.Round(
                        (decimal)latest.TrialConversions / latest.TrialSubscriptions * 100,
                        1
                    )
                    : 0,
            ChurnRate =
                latest != null && latest.ActiveSubscriptions > 0
                    ? Math.Round(
                        (decimal)latest.ChurnedSubscriptions / latest.ActiveSubscriptions * 100,
                        1
                    )
                    : 0,
            NetRevenueRetention =
                latest != null && latest.MrrStart > 0
                    ? Math.Round((latest.MrrEnd - latest.MrrNew) / latest.MrrStart * 100, 1)
                    : 100,
            // Always include all sections for a full report
            MrrMovements = snapshots
                .OrderBy(s => s.Month)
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
                .ToList(),
        };

        var restrictedFields = await AnalyticsExportRedactionHelper.ResolveRestrictedFieldsAsync(
            _restrictedFieldsResolver,
            _currentUser,
            ct
        );
        exportData = AnalyticsExportRedactionHelper.Scrub(exportData, restrictedFields);

        return Result.Success(await _exportService.GeneratePdfAsync(exportData, ct));
    }
}
