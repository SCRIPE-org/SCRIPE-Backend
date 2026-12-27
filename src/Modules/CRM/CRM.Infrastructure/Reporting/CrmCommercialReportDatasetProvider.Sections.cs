using System.Globalization;
using Core.Application.Documents;
using CRM.Application.DTOs.Reports;

namespace CRM.Infrastructure.Reporting;

public sealed partial class CrmCommercialReportDatasetProvider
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

    private static ReportTableSection BuildCurrencySummarySection(
        PipelineReportDto report,
        bool isAr,
        bool formatted
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("currency", "Currency", "العملة", ReportColumnKind.Text, 0.9f, bold: true),
            Col(
                "openDeals",
                "Open Deals",
                "صفقات مفتوحة",
                ReportColumnKind.Number,
                0.9f,
                right: true
            ),
            Col(
                "openAmount",
                "Open Value",
                "القيمة المفتوحة",
                ReportColumnKind.Currency,
                1.3f,
                right: true
            ),
            Col(
                "weightedAmount",
                "Weighted Forecast",
                "التوقع المرجح",
                ReportColumnKind.Currency,
                1.3f,
                right: true
            ),
            Col("wonDeals", "Won", "رابحة", ReportColumnKind.Number, 0.7f, right: true),
            Col(
                "wonAmount",
                "Won Value",
                "قيمة الرابحة",
                ReportColumnKind.Currency,
                1.2f,
                right: true
            ),
            Col("lostDeals", "Lost", "خاسرة", ReportColumnKind.Number, 0.7f, right: true),
            Col(
                "lostAmount",
                "Lost Value",
                "قيمة الخاسرة",
                ReportColumnKind.Currency,
                1.2f,
                right: true
            ),
        ];

        var rows = report
            .CurrencyBreakdowns.Select(b =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["currency"] = b.CurrencyCode,
                        ["openDeals"] = b.OpenDealsCount.ToString(CultureInfo.InvariantCulture),
                        ["openAmount"] = FormatAmount(
                            b.TotalOpenAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                        ["weightedAmount"] = FormatAmount(
                            b.TotalWeightedAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                        ["wonDeals"] = b.WonDealsCount.ToString(CultureInfo.InvariantCulture),
                        ["wonAmount"] = FormatAmount(
                            b.TotalWonAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                        ["lostDeals"] = b.LostDealsCount.ToString(CultureInfo.InvariantCulture),
                        ["lostAmount"] = FormatAmount(
                            b.TotalLostAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "ملخص مسار الصفقات حسب العملة" : "Currency-Isolated Pipeline Summary",
            cols,
            rows,
            isAr ? "فئات العملات المعزولة" : "Isolated currency buckets"
        );
    }

    private static ReportTableSection BuildStagesSection(
        PipelineReportDto report,
        bool isAr,
        bool formatted
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("currency", "Currency", "العملة", ReportColumnKind.Text, 0.8f, bold: true),
            Col("sortOrder", "#", "#", ReportColumnKind.Number, 0.5f, right: true),
            Col("stage", "Stage", "المرحلة", ReportColumnKind.Text, 1.8f, bold: true),
            Col(
                "probability",
                "Win Prob %",
                "احتمال الفوز %",
                ReportColumnKind.Percent,
                0.9f,
                right: true
            ),
            Col("verifiedGate", "Verified Gate", "بوابة التحقق", ReportColumnKind.Text, 1.0f),
            Col("deals", "Deals", "الصفقات", ReportColumnKind.Number, 0.8f, right: true),
            Col(
                "totalAmount",
                "Total Amount",
                "القيمة الإجمالية",
                ReportColumnKind.Currency,
                1.3f,
                right: true
            ),
            Col(
                "weightedAmount",
                "Weighted Forecast",
                "التوقع المرجح",
                ReportColumnKind.Currency,
                1.3f,
                right: true
            ),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        foreach (var bucket in report.CurrencyBreakdowns)
        {
            foreach (var st in bucket.Stages)
            {
                rows.Add(
                    new Dictionary<string, string?>
                    {
                        ["currency"] = bucket.CurrencyCode,
                        ["sortOrder"] = st.SortOrder.ToString(CultureInfo.InvariantCulture),
                        ["stage"] =
                            isAr && !string.IsNullOrWhiteSpace(st.LabelAr)
                                ? st.LabelAr!
                                : st.LabelEn,
                        ["probability"] = (st.WinProbabilityPercent ?? 0m).ToString(
                            "F1",
                            CultureInfo.InvariantCulture
                        ),
                        ["verifiedGate"] = st.RequiresVerifiedContact
                            ? (isAr ? "نعم" : "Required")
                            : (isAr ? "لا" : "Optional"),
                        ["deals"] = st.DealCount.ToString(CultureInfo.InvariantCulture),
                        ["totalAmount"] = FormatAmount(
                            st.TotalAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                        ["weightedAmount"] = FormatAmount(
                            st.WeightedAmount,
                            report.IsAmountMasked,
                            isAr,
                            formatted
                        ),
                    }
                );
            }
        }

        return new ReportTableSection(
            isAr ? "تفصيل مراحل الصفقات والتوقعات" : "Pipeline Stage Velocity & Weighted Forecast",
            cols,
            rows
        );
    }

    private static ReportTableSection BuildFunnelAndTelemetrySection(
        PipelineReportDto report,
        bool isAr
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("category", "Category", "الفئة", ReportColumnKind.Text, 1.3f, bold: true),
            Col("metric", "Metric", "المؤشر", ReportColumnKind.Text, 1.8f),
            Col("value", "Value", "القيمة", ReportColumnKind.Text, 1.0f, right: true, bold: true),
        ];

        var f = report.LeadFunnel;
        var w = report.WinLoss;
        var a = report.Activities;
        var secF = isAr ? "قمع العملاء" : "Lead Funnel";
        var secW = isAr ? "سرعة الإغلاق" : "Win/Loss Velocity";
        var secA = isAr ? "الأنشطة" : "Activities";

        static IReadOnlyDictionary<string, string?> Row(string c, string m, string v) =>
            new Dictionary<string, string?>
            {
                ["category"] = c,
                ["metric"] = m,
                ["value"] = v,
            };

        IReadOnlyList<IReadOnlyDictionary<string, string?>> rows =
        [
            Row(
                secF,
                isAr ? "إجمالي العملاء المحتملين" : "Total Scoped Leads",
                f.TotalLeads.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secF,
                isAr ? "جديد" : "New Intake",
                f.NewCount.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secF,
                isAr ? "قيد المتابعة" : "Working",
                f.WorkingCount.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secF,
                isAr ? "مؤهل" : "Qualified",
                $"{f.QualifiedCount} ({f.QualificationRatePercent:F1}%)"
            ),
            Row(
                secF,
                isAr ? "تم التحويل" : "Converted",
                $"{f.ConvertedCount} ({f.ConversionRatePercent:F1}%)"
            ),
            Row(
                secF,
                isAr ? "مستبعد" : "Disqualified",
                f.DisqualifiedCount.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secW,
                isAr ? "إجمالي الصفقات المغلقة" : "Total Closed Deals",
                w.TotalClosedCount.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secW,
                isAr ? "معدل الفوز" : "Win Rate",
                $"{w.WinRatePercent:F1}% ({w.WonCount}/{w.LostCount})"
            ),
            Row(
                secW,
                isAr ? "متوسط دورة الإغلاق" : "Avg Deal Cycle",
                $"{w.AverageDealCycleDays:F1} {(isAr ? "يوم" : "days")}"
            ),
            Row(
                secA,
                isAr ? "إجمالي الأنشطة" : "Total Activities",
                a.TotalActivitiesCount.ToString(CultureInfo.InvariantCulture)
            ),
            Row(
                secA,
                isAr ? "الملاحظات / المكالمات / الاجتماعات" : "Notes / Calls / Meetings",
                $"{a.NotesCount} / {a.CallsCount} / {a.MeetingsCount}"
            ),
            Row(
                secA,
                isAr ? "المراسلات / المتابعات المجدولة" : "Outbound / Follow-Ups",
                $"{a.CommunicationsSentCount} / {a.FollowUpsScheduledCount}"
            ),
        ];

        return new ReportTableSection(
            isAr ? "قمع التحويل وإحصاءات الأنشطة" : "Lead Funnel, Win/Loss & Activity Telemetry",
            cols,
            rows
        );
    }

    private static string FormatAmount(decimal amount, bool isMasked, bool isAr, bool formatted) =>
        isMasked
            ? (isAr ? "مقيد" : "Restricted")
            : amount.ToString(formatted ? "N2" : "F2", CultureInfo.InvariantCulture);
}
