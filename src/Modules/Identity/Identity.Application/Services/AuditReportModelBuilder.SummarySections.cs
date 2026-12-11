using System.Globalization;
using Core.Application.Documents;
using Core.Application.DTOs;

namespace Identity.Application.Services;

public static partial class AuditReportModelBuilder
{
    private static ReportTableSection BuildTopUsersSection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "username",
                "User",
                "المستخدم",
                ReportColumnKind.Text,
                RelativeWidth: 2f,
                IsBold: true
            ),
            new(
                "events",
                "Events",
                "الأحداث",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "failures",
                "Failures",
                "الإخفاقات",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = data
            .TopUsers.Select(u =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["username"] = u.Username,
                        ["events"] = u.EventCount.ToString(CultureInfo.InvariantCulture),
                        ["failures"] = u.FailureCount.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "أكثر المستخدمين نشاطاً" : "Top Users",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildTopIpsSection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "ipAddress",
                "IP Address",
                "عنوان IP",
                ReportColumnKind.Text,
                RelativeWidth: 1.5f,
                IsBold: true
            ),
            new(
                "events",
                "Events",
                "الأحداث",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "failures",
                "Failures",
                "الإخفاقات",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "lastUsername",
                "Last User",
                "آخر مستخدم",
                ReportColumnKind.Text,
                RelativeWidth: 1.5f
            ),
        };

        var rows = data
            .TopIPs.Select(ip =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["ipAddress"] = ip.IpAddress,
                        ["events"] = ip.EventCount.ToString(CultureInfo.InvariantCulture),
                        ["failures"] = ip.FailureCount.ToString(CultureInfo.InvariantCulture),
                        ["lastUsername"] = ip.LastUsername,
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "أكثر عناوين IP" : "Top IP Addresses",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildSecurityEventsSection(AuditExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "eventType",
                "Security Event",
                "الحدث الأمني",
                ReportColumnKind.StatusBadge,
                RelativeWidth: 1.8f,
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
                "lastOccurrence",
                "Last Occurrence",
                "آخر حدوث",
                ReportColumnKind.DateTime,
                RelativeWidth: 1.4f
            ),
        };

        var rows = data
            .SecurityEvents.Select(s =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["eventType"] = s.EventType,
                        ["count"] = s.Count.ToString(CultureInfo.InvariantCulture),
                        ["lastOccurrence"] = s.LastOccurrence?.ToString(
                            "yyyy-MM-dd HH:mm:ss",
                            CultureInfo.InvariantCulture
                        ),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "الأحداث الأمنية" : "Security Events",
            Columns: cols,
            Rows: rows
        );
    }
}
