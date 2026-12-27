using System.Globalization;
using Core.Application.Documents;
using Core.Application.DTOs;

namespace Identity.Application.Services;

public static partial class AuditReportModelBuilder
{
    private static List<ReportTableSection> BuildSections(
        AuditExportData data,
        AuditReportScope scope,
        bool forTabularExport,
        bool isAr
    )
    {
        var sections = new List<ReportTableSection>();
        var eventsSection = BuildAuditRowsSection(data, isAr);

        if (forTabularExport)
        {
            if (eventsSection.Rows.Count > 0 || scope != AuditReportScope.Overview)
            {
                sections.Add(eventsSection);
            }
            else if (data.EventDistribution.Count > 0)
            {
                sections.Add(BuildEventDistributionSection(data, isAr));
            }
            else
            {
                sections.Add(eventsSection);
            }

            return sections;
        }

        if (scope is AuditReportScope.Audit or AuditReportScope.Security)
        {
            sections.Add(eventsSection);
        }

        if (data.EventDistribution.Count > 0)
        {
            sections.Add(BuildEventDistributionSection(data, isAr));
        }

        if (data.DailyActivity.Count > 0)
        {
            sections.Add(BuildDailyActivitySection(data, isAr));
        }

        if (data.TopUsers.Count > 0)
        {
            sections.Add(BuildTopUsersSection(data, isAr));
        }

        if (data.TopIPs.Count > 0)
        {
            sections.Add(BuildTopIpsSection(data, isAr));
        }

        if (data.SecurityEvents.Count > 0)
        {
            sections.Add(BuildSecurityEventsSection(data, isAr));
        }

        if (
            scope is AuditReportScope.Overview or AuditReportScope.Analytics
            && eventsSection.Rows.Count > 0
        )
        {
            sections.Add(eventsSection);
        }

        if (sections.Count == 0)
        {
            sections.Add(eventsSection);
        }

        return sections;
    }

    private static ReportTableSection BuildAuditRowsSection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "timestamp",
                "Timestamp (UTC)",
                "الوقت (UTC)",
                ReportColumnKind.DateTime,
                RelativeWidth: 1.3f
            ),
            new(
                "eventType",
                "Event Type",
                "نوع الحدث",
                ReportColumnKind.StatusBadge,
                RelativeWidth: 1.2f,
                IsBold: true
            ),
            new("httpMethod", "Method", "الطريقة", ReportColumnKind.Text, RelativeWidth: 0.7f),
            new("endpoint", "Endpoint", "المسار", ReportColumnKind.Text, RelativeWidth: 1.8f),
            new("entityType", "Entity", "الكيان", ReportColumnKind.Text, RelativeWidth: 1f),
            new("entityId", "Entity ID", "معرف الكيان", ReportColumnKind.Text, RelativeWidth: 1f),
            new("username", "User", "المستخدم", ReportColumnKind.Text, RelativeWidth: 1.2f),
            new("isOperationalUser", "User", "مشرف", ReportColumnKind.Text, RelativeWidth: 0.6f),
            new("ipAddress", "IP Address", "عنوان IP", ReportColumnKind.Text, RelativeWidth: 1f),
            new("status", "Status", "الحالة", ReportColumnKind.StatusBadge, RelativeWidth: 0.8f),
            new("errorMessage", "Error", "الخطأ", ReportColumnKind.Text, RelativeWidth: 1.5f),
        };

        var rows = data
            .Rows.Select(r =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["timestamp"] = r.Timestamp.ToString(
                            "yyyy-MM-dd HH:mm:ss",
                            CultureInfo.InvariantCulture
                        ),
                        ["eventType"] = r.EventType,
                        ["httpMethod"] = r.HttpMethod,
                        ["endpoint"] = r.Endpoint,
                        ["entityType"] = r.EntityType,
                        ["entityId"] = r.EntityId,
                        ["username"] = r.Username,
                        ["isOperationalUser"] = r.IsOperationalUser ? (isAr ? "نعم" : "Yes") : (isAr ? "لا" : "No"),
                        ["ipAddress"] = r.IpAddress,
                        ["status"] = r.IsSuccess
                            ? (isAr ? "ناجح" : "Success")
                            : (isAr ? "فاشل" : "Failed"),
                        ["errorMessage"] = r.ErrorMessage,
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "سجل التدقيق" : "Audit Events",
            Columns: cols,
            Rows: rows,
            EmptyMessage: isAr ? "لا توجد سجلات مطابقة." : "No matching audit records found."
        );
    }

    private static ReportTableSection BuildEventDistributionSection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "eventType",
                "Event Type",
                "نوع الحدث",
                ReportColumnKind.Text,
                RelativeWidth: 2f,
                IsBold: true
            ),
            new(
                "count",
                "Count",
                "العدد",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "percentage",
                "Share (%)",
                "النسبة (%)",
                ReportColumnKind.Percent,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = data
            .EventDistribution.Select(e =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["eventType"] = e.EventType,
                        ["count"] = e.Count.ToString(CultureInfo.InvariantCulture),
                        ["percentage"] = e.Percentage.ToString("F1", CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "توزيع الأحداث" : "Event Distribution",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildDailyActivitySection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "date",
                "Date",
                "التاريخ",
                ReportColumnKind.Date,
                RelativeWidth: 1.2f,
                IsBold: true
            ),
            new(
                "total",
                "Total",
                "الإجمالي",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "success",
                "Success",
                "الناجحة",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "failure",
                "Failure",
                "الفاشلة",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = data
            .DailyActivity.Select(d =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["date"] = d.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        ["total"] = d.Total.ToString(CultureInfo.InvariantCulture),
                        ["success"] = d.Success.ToString(CultureInfo.InvariantCulture),
                        ["failure"] = d.Failure.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "النشاط اليومي" : "Daily Activity",
            Columns: cols,
            Rows: rows
        );
    }
}
