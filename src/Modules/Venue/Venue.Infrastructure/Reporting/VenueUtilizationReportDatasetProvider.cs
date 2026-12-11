using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Venue.Infrastructure.Reporting;

/// <summary>
/// Sovereign Venue dataset provider for <c>venue.utilization</c>, delegating facility scope,
/// timezone normalization, hourly load buckets, and resource activity to <see cref="GetVenueOverviewQuery"/>.
/// </summary>
public sealed partial class VenueUtilizationReportDatasetProvider : IReportDatasetProvider
{
    public const string ReportKeyValue = "venue.utilization";

    private readonly ISender _sender;
    private readonly ICurrentUser _currentUser;

    public VenueUtilizationReportDatasetProvider(ISender sender, ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(currentUser);
        _sender = sender;
        _currentUser = currentUser;
    }

    /// <inheritdoc />
    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "Venue",
            TitleEn: "Venue Operational Utilization & Capacity Report",
            TitleAr: "تقرير التشغيل والاستغلال للمنشآت والملاعب",
            DescriptionEn: "Facility operational overview, hourly reservation load distribution, resource utilization activity, status breakdown, and upcoming schedule queue.",
            DescriptionAr: "نظرة عامة تشغيلية للمنشأة، وتوزيع الأحمال الساعية للحجوزات، ونشاط استغلال الموارد، وتوزيع الحالات، وجدول الحجوزات القادمة.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "Venue.Enabled",
            RequiredPermission: "venue-dashboard.view",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            ],
            DefaultOrientation: DocumentOrientation.Portrait,
            EstimatedMaxSyncRows: 500
        );

    /// <inheritdoc />
    public async Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        var isAr =
            !string.IsNullOrWhiteSpace(context.Locale)
            && context.Locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        var facilityId = TryGetFilter(context.Filters, "facilityId", "facility");
        var requestedDate = TryGetFilter(context.Filters, "date", "localDate")
            ?? context.FromUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var queryResult = await _sender.Send(
            new GetVenueOverviewQuery(FacilityId: facilityId, Date: requestedDate),
            ct
        );
        if (queryResult.IsFailure)
            return Result.Failure<ReportDocumentModel>(queryResult.Error);

        var overview = queryResult.Value;
        var effectiveTimeZone = !string.IsNullOrWhiteSpace(context.TimeZoneId)
            ? context.TimeZoneId
            : overview.TimeZoneId;

        var sections = context.RequestedFormat is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv
            ? new[] { BuildUnifiedCsvSection(overview, isAr) }
            : new[]
            {
                BuildHourlyLoadSection(overview, isAr),
                BuildResourceActivitySection(overview, isAr),
                BuildAtAGlanceSection(overview, isAr),
                BuildUpNextSection(overview, isAr),
            };

        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser.Username)
            ? _currentUser.Username
            : _currentUser.GetClaim("email");

        var facilitySubtitle = string.IsNullOrWhiteSpace(overview.FacilityName)
            ? (isAr ? "لا توجد منشآت نشطة" : "No active facility in scope")
            : overview.FacilityName;

        var periodDate = DateOnly.TryParseExact(
            overview.LocalDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedLocal
        )
            ? parsedLocal.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            : context.FromUtc;

        return Result.Success(
            new ReportDocumentModel(
                ReportKey: Descriptor.ReportKey,
                ArtifactClass: Descriptor.ArtifactClass,
                Title: isAr ? Descriptor.TitleAr : Descriptor.TitleEn,
                GeneratedAtUtc: overview.AsOfUtc,
                Subtitle: $"{facilitySubtitle} • {overview.LocalDate} ({overview.TimeZoneId})",
                CategoryBadge: isAr ? "تشغيلي • المنشآت" : "OPERATIONS • VENUE",
                ScopeBadgeLabel: ResolveScopeLabel(context, isAr),
                GeneratedByDisplay: actorDisplay,
                PeriodFromUtc: periodDate,
                PeriodToUtc: context.ToUtc ?? periodDate,
                TimeZoneId: effectiveTimeZone,
                AppliedFilters: BuildAppliedFilters(overview, facilityId, requestedDate, isAr),
                KpiCards: BuildKpiCards(overview, isAr),
                Charts: BuildCharts(overview, isAr),
                Sections: sections,
                Footnotes: BuildFootnotes(overview, isAr),
                Orientation: context.Orientation ?? Descriptor.DefaultOrientation
            )
        );
    }

    private string ResolveScopeLabel(ReportExecutionContext context, bool isAr)
    {
        if (isAr)
        {
            if (!string.IsNullOrWhiteSpace(context.ScopeSummaryAr))
                return context.ScopeSummaryAr;
            return _currentUser.IsSystemProtectedAdmin
                ? "كافة منشآت المستأجر"
                : "نطاق المنشآت المحدد";
        }

        if (!string.IsNullOrWhiteSpace(context.ScopeSummaryEn))
            return context.ScopeSummaryEn;
        return _currentUser.IsSystemProtectedAdmin
            ? "All Tenant Facilities"
            : "Scoped Venue Access";
    }

    private static string? TryGetFilter(
        IReadOnlyDictionary<string, string>? filters,
        params string[] keys
    )
    {
        if (filters is null || filters.Count == 0)
            return null;

        foreach (var key in keys)
        {
            if (filters.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                return val.Trim();

            var match = filters.FirstOrDefault(kv =>
                string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)
            );
            if (!string.IsNullOrWhiteSpace(match.Value))
                return match.Value.Trim();
        }

        return null;
    }

    private static IReadOnlyList<KeyValuePair<string, string>> BuildAppliedFilters(
        VenueOverviewDto overview,
        string? requestedFacilityId,
        string? requestedDate,
        bool isAr
    )
    {
        var list = new List<KeyValuePair<string, string>>
        {
            new(
                isAr ? "المنشأة" : "Facility",
                string.IsNullOrWhiteSpace(overview.FacilityName)
                    ? (requestedFacilityId ?? (isAr ? "افتراضي" : "Default"))
                    : overview.FacilityName
            ),
            new(isAr ? "التاريخ" : "Date", requestedDate ?? overview.LocalDate),
            new(isAr ? "المنطقة الزمنية" : "Time Zone", overview.TimeZoneId),
        };
        return list;
    }

    private static IReadOnlyList<ReportKpiCard> BuildKpiCards(VenueOverviewDto overview, bool isAr)
    {
        var k = overview.Kpis;
        return
        [
            new(
                isAr ? "حجوزات اليوم" : "Today's Reservations",
                k.TodayReservationsCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"{k.TodayReservationsConfirmedCount} مؤكد • {k.TodayReservationsCheckedInCount} مسجل دخول"
                    : $"{k.TodayReservationsConfirmedCount} confirmed • {k.TodayReservationsCheckedInCount} checked in",
                NexusDocumentPalette.InfoHex,
                k.TodayReservationsCount > 0
            ),
            new(
                isAr ? "الموارد النشطة" : "Active Resources",
                k.ActiveResourcesCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"{overview.ResourceActivity.Count} مورد منشور في المنشأة"
                    : $"{overview.ResourceActivity.Count} published resources in facility",
                NexusDocumentPalette.SuccessHex,
                k.ActiveResourcesCount > 0
            ),
            new(
                isAr ? "قيد التشغيل الآن" : "Checked-In Now",
                k.CheckedInNowCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr ? "الحجوزات الجارية حالياً" : "Currently active reservations",
                NexusDocumentPalette.LightAccentTextHex,
                true
            ),
            new(
                isAr ? "الحجوزات المعلقة" : "Active Holds",
                k.ActiveHoldsCount.ToString("N0", CultureInfo.InvariantCulture),
                k.NearestHoldExpiryUtc.HasValue
                    ? (
                        isAr
                            ? $"أقرب انتهاء: {k.NearestHoldExpiryUtc.Value:HH:mm} UTC"
                            : $"Nearest expiry: {k.NearestHoldExpiryUtc.Value:HH:mm} UTC"
                    )
                    : (isAr ? "لا توجد فترات تعليق نشطة" : "No pending hold expirations"),
                NexusDocumentPalette.WarningHex,
                k.ActiveHoldsCount == 0
            ),
        ];
    }

    private static IReadOnlyList<ReportChartModel> BuildCharts(VenueOverviewDto overview, bool isAr)
    {
        var charts = new List<ReportChartModel>();

        var hourlyPoints = overview
            .HourlyLoad.Where(h => h.Total > 0)
            .Select(h => new ReportChartPoint(h.Label, h.Total))
            .ToList();

        if (hourlyPoints.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    isAr ? "التوزيع الساعي للحجوزات" : "Hourly Reservation Load",
                    ReportChartKind.Bar,
                    hourlyPoints,
                    isAr
                        ? "عدد الحجوزات النشطة حسب الساعة المحلية"
                        : "Reservation load by local hour",
                    ValueFormat: "N0"
                )
            );
        }

        if (overview.AtAGlance.Count > 0)
        {
            var statusPoints = overview
                .AtAGlance.Select(
                    (s, idx) =>
                        new ReportChartPoint(
                            s.Status,
                            s.Count,
                            ColorHex: NexusDocumentPalette.CvdChartPalette[
                                idx % NexusDocumentPalette.CvdChartPalette.Count
                            ]
                        )
                )
                .ToList();

            charts.Add(
                new ReportChartModel(
                    isAr ? "توزيع الحالات التشغيلية" : "Reservation Status Breakdown",
                    ReportChartKind.HorizontalBar,
                    statusPoints,
                    isAr ? "إجمالي الحجوزات حسب الحالة" : "Total reservations by status",
                    ValueFormat: "N0"
                )
            );
        }

        return charts;
    }

    private static IReadOnlyList<string> BuildFootnotes(VenueOverviewDto overview, bool isAr)
    {
        var notes = new List<string>
        {
            isAr
                ? $"تم تجميع المقاييس ضمن نطاق المنشآت المعتمد لليوم المحلي {overview.LocalDate} ({overview.TimeZoneId})."
                : $"Metrics aggregated under authorized facility scope for local date {overview.LocalDate} ({overview.TimeZoneId}).",
        };

        if (string.Equals(overview.Stage, "limited", StringComparison.OrdinalIgnoreCase))
        {
            notes.Add(
                isAr
                    ? "ملاحظة: تجاوزت حجوزات اليوم الحد السريع للعرض (500 سجل) وتم تقليص القائمة التشغيلية."
                    : "Note: Daily allocations exceeded the fast-overview cap (500 rows) and were bounded."
            );
        }

        return notes;
    }
}
