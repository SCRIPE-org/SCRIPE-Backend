using System.Globalization;
using Core.Application.Documents;
using CRM.Application.DTOs.Reports;

namespace CRM.Infrastructure.Reporting;

public sealed partial class CrmCommercialReportDatasetProvider
{
    private static ReportTableSection BuildUnifiedCsvSection(
        PipelineReportDto report,
        bool isAr,
        bool formatted
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("section", "Section", "القسم", ReportColumnKind.Text),
            Col("metric", "Metric", "المؤشر", ReportColumnKind.Text),
            Col("currency", "Currency", "العملة", ReportColumnKind.Text),
            Col("count", "Count", "العدد", ReportColumnKind.Number),
            Col("totalValue", "TotalValue", "القيمة الإجمالية", ReportColumnKind.Currency),
            Col("weightedForecast", "WeightedForecast", "التوقع المرجح", ReportColumnKind.Currency),
            Col(
                "probabilityPercent",
                "ProbabilityPercent",
                "نسبة الاحتمال (%)",
                ReportColumnKind.Percent
            ),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        static IReadOnlyDictionary<string, string?> CsvRow(
            string s,
            string m,
            string cur,
            string cnt,
            string val,
            string wf,
            string p
        ) =>
            new Dictionary<string, string?>
            {
                ["section"] = s,
                ["metric"] = m,
                ["currency"] = cur,
                ["count"] = cnt,
                ["totalValue"] = val,
                ["weightedForecast"] = wf,
                ["probabilityPercent"] = p,
            };

        var secPipe = isAr ? "ملخص المسار" : "Pipeline Summary";
        var secStage = isAr ? "توزيع المراحل" : "Stage Breakdown";
        foreach (var b in report.CurrencyBreakdowns)
        {
            rows.Add(
                CsvRow(
                    secPipe,
                    isAr ? "الصفقات المفتوحة النشطة" : "Active Open Deals",
                    b.CurrencyCode,
                    b.OpenDealsCount.ToString(CultureInfo.InvariantCulture),
                    FormatAmount(b.TotalOpenAmount, report.IsAmountMasked, isAr, formatted),
                    FormatAmount(b.TotalWeightedAmount, report.IsAmountMasked, isAr, formatted),
                    ""
                )
            );
            rows.Add(
                CsvRow(
                    secPipe,
                    isAr ? "الصفقات المغلقة الرابحة" : "Closed Won Deals",
                    b.CurrencyCode,
                    b.WonDealsCount.ToString(CultureInfo.InvariantCulture),
                    FormatAmount(b.TotalWonAmount, report.IsAmountMasked, isAr, formatted),
                    "",
                    "100"
                )
            );
            rows.Add(
                CsvRow(
                    secPipe,
                    isAr ? "الصفقات المغلقة الخاسرة" : "Closed Lost Deals",
                    b.CurrencyCode,
                    b.LostDealsCount.ToString(CultureInfo.InvariantCulture),
                    FormatAmount(b.TotalLostAmount, report.IsAmountMasked, isAr, formatted),
                    "",
                    "0"
                )
            );
            foreach (var st in b.Stages)
            {
                var stName =
                    isAr && !string.IsNullOrWhiteSpace(st.LabelAr) ? st.LabelAr! : st.LabelEn;
                rows.Add(
                    CsvRow(
                        secStage,
                        stName,
                        b.CurrencyCode,
                        st.DealCount.ToString(CultureInfo.InvariantCulture),
                        FormatAmount(st.TotalAmount, report.IsAmountMasked, isAr, formatted),
                        FormatAmount(st.WeightedAmount, report.IsAmountMasked, isAr, formatted),
                        (st.WinProbabilityPercent ?? 0m).ToString(
                            "F1",
                            CultureInfo.InvariantCulture
                        )
                    )
                );
            }
        }

        var f = report.LeadFunnel;
        var secF = isAr ? "قمع العملاء المحتملين" : "Lead Funnel";
        rows.Add(
            CsvRow(
                secF,
                isAr ? "إجمالي العملاء المحتملين" : "Total Leads",
                "",
                f.TotalLeads.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secF,
                isAr ? "جديد" : "New Intake",
                "",
                f.NewCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secF,
                isAr ? "قيد المتابعة" : "Working",
                "",
                f.WorkingCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secF,
                isAr ? "مؤهل" : "Qualified",
                "",
                f.QualifiedCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                f.QualificationRatePercent.ToString("F1", CultureInfo.InvariantCulture)
            )
        );
        rows.Add(
            CsvRow(
                secF,
                isAr ? "تم التحويل" : "Converted",
                "",
                f.ConvertedCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                f.ConversionRatePercent.ToString("F1", CultureInfo.InvariantCulture)
            )
        );
        rows.Add(
            CsvRow(
                secF,
                isAr ? "مستبعد" : "Disqualified",
                "",
                f.DisqualifiedCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );

        var w = report.WinLoss;
        var secW = isAr ? "سرعة الفوز والخسارة" : "Win/Loss Velocity";
        rows.Add(
            CsvRow(
                secW,
                isAr ? "إجمالي المغلقة" : "Total Closed",
                "",
                w.TotalClosedCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                w.WinRatePercent.ToString("F1", CultureInfo.InvariantCulture)
            )
        );
        rows.Add(
            CsvRow(
                secW,
                isAr ? "عدد الصفقات الرابحة" : "Won Count",
                "",
                w.WonCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secW,
                isAr ? "عدد الصفقات الخاسرة" : "Lost Count",
                "",
                w.LostCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secW,
                isAr ? "متوسط أيام الإغلاق" : "Avg Days to Close",
                "",
                w.AverageDealCycleDays.ToString("F1", CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );

        var a = report.Activities;
        var secA = isAr ? "الأنشطة" : "Activities";
        rows.Add(
            CsvRow(
                secA,
                isAr ? "إجمالي الأنشطة" : "Total Activities",
                "",
                a.TotalActivitiesCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secA,
                isAr ? "الملاحظات المسجلة" : "Notes Logged",
                "",
                a.NotesCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secA,
                isAr ? "المكالمات المسجلة" : "Calls Logged",
                "",
                a.CallsCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secA,
                isAr ? "الاجتماعات المنعقدة" : "Meetings Logged",
                "",
                a.MeetingsCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secA,
                isAr ? "المراسلات المرسلة" : "Communications Sent",
                "",
                a.CommunicationsSentCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );
        rows.Add(
            CsvRow(
                secA,
                isAr ? "مهام المتابعة المرتبطة" : "Follow-Ups Linked",
                "",
                a.FollowUpsScheduledCount.ToString(CultureInfo.InvariantCulture),
                "",
                "",
                ""
            )
        );

        return new ReportTableSection(
            isAr ? "التقرير التجاري الموحد" : "Commercial Pipeline Summary",
            cols,
            rows
        );
    }
}
