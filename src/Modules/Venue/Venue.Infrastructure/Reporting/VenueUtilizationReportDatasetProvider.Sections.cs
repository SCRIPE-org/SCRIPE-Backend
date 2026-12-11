using System.Globalization;
using Core.Application.Documents;
using Venue.Application.DTOs;

namespace Venue.Infrastructure.Reporting;

public sealed partial class VenueUtilizationReportDatasetProvider
{
    private static ReportColumnSpec Col(
        string key,
        string en,
        string ar,
        ReportColumnKind kind,
        float w = 1f,
        bool right = false,
        bool bold = false
    ) => new(key, en, ar, kind, RelativeWidth: w, AlignRight: right, IsBold: bold);

    private static ReportTableSection BuildHourlyLoadSection(VenueOverviewDto overview, bool isAr)
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("hour", "Hour", "الساعة", ReportColumnKind.Text, 1.0f, bold: true),
            Col("held", "Held", "معلق", ReportColumnKind.Number, 0.8f, right: true),
            Col("confirmed", "Confirmed", "مؤكد", ReportColumnKind.Number, 0.9f, right: true),
            Col("checkedIn", "Checked In", "مسجل دخول", ReportColumnKind.Number, 1.0f, right: true),
            Col("completed", "Completed", "مكتمل", ReportColumnKind.Number, 0.9f, right: true),
            Col("other", "Other", "أخرى", ReportColumnKind.Number, 0.8f, right: true),
            Col(
                "total",
                "Total",
                "الإجمالي",
                ReportColumnKind.Number,
                0.9f,
                right: true,
                bold: true
            ),
        ];

        var rows = overview
            .HourlyLoad.Select(h =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["hour"] = h.Label,
                        ["held"] = h.Held.ToString(CultureInfo.InvariantCulture),
                        ["confirmed"] = h.Confirmed.ToString(CultureInfo.InvariantCulture),
                        ["checkedIn"] = h.CheckedIn.ToString(CultureInfo.InvariantCulture),
                        ["completed"] = h.Completed.ToString(CultureInfo.InvariantCulture),
                        ["other"] = h.Other.ToString(CultureInfo.InvariantCulture),
                        ["total"] = h.Total.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "الحمل الساعي للحجوزات" : "Hourly Reservation Load",
            cols,
            rows,
            isAr
                ? $"توزيع الـ 24 ساعة بالتوقيت المحلي ({overview.TimeZoneId})"
                : $"24-hour local distribution ({overview.TimeZoneId})",
            EmptyMessage: isAr ? "لا توجد حجوزات مسجلة" : "No reservations recorded"
        );
    }

    private static ReportTableSection BuildResourceActivitySection(
        VenueOverviewDto overview,
        bool isAr
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("resource", "Resource", "المورد", ReportColumnKind.Text, 1.5f, bold: true),
            Col("status", "Status", "الحالة", ReportColumnKind.StatusBadge, 1.0f),
            Col("reservation", "Reservation #", "رقم الحجز", ReportColumnKind.Text, 1.1f),
            Col("customer", "Customer", "العميل", ReportColumnKind.Text, 1.4f),
            Col(
                "startUtc",
                "Window Start (UTC)",
                "بداية الفترة (UTC)",
                ReportColumnKind.DateTime,
                1.2f
            ),
            Col(
                "endUtc",
                "Window End (UTC)",
                "نهاية الفترة (UTC)",
                ReportColumnKind.DateTime,
                1.2f
            ),
        ];

        var rows = overview
            .ResourceActivity.Select(r =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["resource"] = r.ResourceName,
                        ["status"] = r.StatusLabel,
                        ["reservation"] = r.ReservationNumber ?? "-",
                        ["customer"] = r.CustomerDisplayName ?? "-",
                        ["startUtc"] = r.CurrentOrNextStartUtc?.ToString(
                            "yyyy-MM-dd HH:mm",
                            CultureInfo.InvariantCulture
                        ),
                        ["endUtc"] = r.CurrentOrNextEndUtc?.ToString(
                            "yyyy-MM-dd HH:mm",
                            CultureInfo.InvariantCulture
                        ),
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "نشاط واستغلال الموارد" : "Resource Utilization & Activity",
            cols,
            rows,
            isAr
                ? "الحالة الحالية أو القادمة لكل مورد"
                : "Current or next active window per resource",
            EmptyMessage: isAr ? "لا توجد موارد منشورة" : "No published resources"
        );
    }

    private static ReportTableSection BuildAtAGlanceSection(VenueOverviewDto overview, bool isAr)
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col(
                "status",
                "Reservation Status",
                "حالة الحجز",
                ReportColumnKind.StatusBadge,
                1.4f,
                bold: true
            ),
            Col("count", "Count", "العدد", ReportColumnKind.Number, 1.0f, right: true),
        ];

        var rows = overview
            .AtAGlance.Select(item =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["status"] = item.Status,
                        ["count"] = item.Count.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "ملخص حالات الحجز" : "At-a-Glance Status Summary",
            cols,
            rows,
            EmptyMessage: isAr ? "لا توجد بيانات" : "No status data"
        );
    }

    private static ReportTableSection BuildUpNextSection(VenueOverviewDto overview, bool isAr)
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col(
                "reservation",
                "Reservation #",
                "رقم الحجز",
                ReportColumnKind.Text,
                1.1f,
                bold: true
            ),
            Col("resource", "Resource", "المورد", ReportColumnKind.Text, 1.3f),
            Col("customer", "Customer", "العميل", ReportColumnKind.Text, 1.3f),
            Col("status", "Status", "الحالة", ReportColumnKind.StatusBadge, 0.9f),
            Col("startLocal", "Start (Local)", "البداية (محلي)", ReportColumnKind.Text, 1.1f),
            Col("endLocal", "End (Local)", "النهاية (محلي)", ReportColumnKind.Text, 1.1f),
        ];

        var rows = overview
            .UpNext.Select(u =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["reservation"] = u.ReservationNumber,
                        ["resource"] = u.ResourceName,
                        ["customer"] = u.CustomerDisplayName ?? "-",
                        ["status"] = u.Status,
                        ["startLocal"] = u.StartLocal,
                        ["endLocal"] = u.EndLocal,
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "الحجوزات القادمة" : "Upcoming Reservations Queue",
            cols,
            rows,
            EmptyMessage: isAr ? "لا توجد حجوزات قادمة" : "No upcoming reservations"
        );
    }

    private static ReportTableSection BuildUnifiedCsvSection(VenueOverviewDto overview, bool isAr)
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("section", "Section", "القسم", ReportColumnKind.Text),
            Col("label", "Label", "البند", ReportColumnKind.Text),
            Col("status", "Status", "الحالة", ReportColumnKind.Text),
            Col("total", "Total", "الإجمالي", ReportColumnKind.Number),
            Col("confirmed", "Confirmed", "مؤكد", ReportColumnKind.Number),
            Col("checkedIn", "CheckedIn", "مسجل دخول", ReportColumnKind.Number),
            Col("held", "Held", "معلق", ReportColumnKind.Number),
            Col("completed", "Completed", "مكتمل", ReportColumnKind.Number),
            Col("reservationNumber", "ReservationNumber", "رقم الحجز", ReportColumnKind.Text),
            Col("customer", "Customer", "العميل", ReportColumnKind.Text),
            Col("startLocal", "StartLocal", "البداية", ReportColumnKind.Text),
            Col("endLocal", "EndLocal", "النهاية", ReportColumnKind.Text),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        var secHourly = isAr ? "الحمل الساعي" : "HourlyLoad";
        var secResource = isAr ? "نشاط الموارد" : "ResourceActivity";
        var secStatus = isAr ? "ملخص الحالات" : "StatusSummary";
        var secUpNext = isAr ? "الحجوزات القادمة" : "UpNext";

        foreach (var h in overview.HourlyLoad)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["section"] = secHourly,
                    ["label"] = h.Label,
                    ["status"] = "",
                    ["total"] = h.Total.ToString(CultureInfo.InvariantCulture),
                    ["confirmed"] = h.Confirmed.ToString(CultureInfo.InvariantCulture),
                    ["checkedIn"] = h.CheckedIn.ToString(CultureInfo.InvariantCulture),
                    ["held"] = h.Held.ToString(CultureInfo.InvariantCulture),
                    ["completed"] = h.Completed.ToString(CultureInfo.InvariantCulture),
                    ["reservationNumber"] = "",
                    ["customer"] = "",
                    ["startLocal"] = "",
                    ["endLocal"] = "",
                }
            );
        }

        foreach (var r in overview.ResourceActivity)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["section"] = secResource,
                    ["label"] = r.ResourceName,
                    ["status"] = r.StatusLabel,
                    ["total"] = "",
                    ["confirmed"] = "",
                    ["checkedIn"] = "",
                    ["held"] = "",
                    ["completed"] = "",
                    ["reservationNumber"] = r.ReservationNumber ?? "",
                    ["customer"] = r.CustomerDisplayName ?? "",
                    ["startLocal"] = r.CurrentOrNextStartUtc?.ToString(
                        "O",
                        CultureInfo.InvariantCulture
                    ) ?? "",
                    ["endLocal"] = r.CurrentOrNextEndUtc?.ToString(
                        "O",
                        CultureInfo.InvariantCulture
                    ) ?? "",
                }
            );
        }

        foreach (var s in overview.AtAGlance)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["section"] = secStatus,
                    ["label"] = s.Status,
                    ["status"] = s.Status,
                    ["total"] = s.Count.ToString(CultureInfo.InvariantCulture),
                    ["confirmed"] = "",
                    ["checkedIn"] = "",
                    ["held"] = "",
                    ["completed"] = "",
                    ["reservationNumber"] = "",
                    ["customer"] = "",
                    ["startLocal"] = "",
                    ["endLocal"] = "",
                }
            );
        }

        foreach (var u in overview.UpNext)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["section"] = secUpNext,
                    ["label"] = u.ResourceName,
                    ["status"] = u.Status,
                    ["total"] = "",
                    ["confirmed"] = "",
                    ["checkedIn"] = "",
                    ["held"] = "",
                    ["completed"] = "",
                    ["reservationNumber"] = u.ReservationNumber,
                    ["customer"] = u.CustomerDisplayName ?? "",
                    ["startLocal"] = u.StartLocal,
                    ["endLocal"] = u.EndLocal,
                }
            );
        }

        return new ReportTableSection(
            isAr ? "تقرير استخدام المنشآت الموحد" : "Unified Venue Utilization Dataset",
            cols,
            rows
        );
    }
}
