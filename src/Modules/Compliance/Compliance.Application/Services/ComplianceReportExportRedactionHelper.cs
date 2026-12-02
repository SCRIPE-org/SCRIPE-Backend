using Compliance.Domain.Entities;
using Core.Application.Abstractions;

namespace Compliance.Application.Services;

/// <summary>
/// Field-level security (FLS) projection and redaction helpers for compliance report exports
/// across CSV, JSON, TSV (XLSX), and TXT (PDF) output formats.
/// </summary>
public static class ComplianceReportExportRedactionHelper
{
    /// <summary>
    /// Placeholder written in plain-text report sections when a non-optional field is restricted.
    /// </summary>
    public const string RedactedPlaceholder = "[REDACTED]";

    private static readonly string[] ResourceNames = ["compliance_reports", "compliance.reports"];

    /// <summary>
    /// Resolves and unions restricted field identifiers for compliance report resources.
    /// Returns an empty set when no resolver is supplied or the caller is the protected system admin.
    /// </summary>
    public static async Task<IReadOnlySet<string>> ResolveRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        ICurrentUser? currentUser,
        CancellationToken ct = default
    )
    {
        if (resolver is null || currentUser?.IsSystemProtectedAdmin == true)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var combined = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in ResourceNames)
        {
            var fields = await resolver.GetRestrictedFieldsAsync(resource, ct);
            foreach (var field in fields)
            {
                combined.Add(field);
            }
        }

        return combined;
    }

    /// <summary>
    /// Projects a <see cref="ComplianceReport"/> into a redacted snapshot with every restricted
    /// field stripped prior to binary or structured file serialization.
    /// </summary>
    public static ProjectedComplianceReport Project(
        ComplianceReport report,
        string tenantId,
        DateTime exportedAtUtc,
        IReadOnlySet<string> restrictedFields
    )
    {
        var hideId = IsRestricted(restrictedFields, "reportId", "id");
        var hideReportType = IsRestricted(restrictedFields, "reportType");
        var hideTitle = IsRestricted(restrictedFields, "title");
        var hideRegulation = IsRestricted(
            restrictedFields,
            "regulation",
            "regulationCode",
            "regulationProfile"
        );
        var hidePeriodStart = IsRestricted(restrictedFields, "periodStart");
        var hidePeriodEnd = IsRestricted(restrictedFields, "periodEnd");
        var hideGeneratedAt = IsRestricted(restrictedFields, "generatedAt");
        var hideExportedAt = IsRestricted(restrictedFields, "exportedAt");
        var hideTenantId = IsRestricted(restrictedFields, "tenantId", "tenantName");
        var hideStatus = IsRestricted(restrictedFields, "status");

        return new ProjectedComplianceReport(
            ReportId: hideId ? null : report.Id,
            ReportType: hideReportType ? null : report.ReportType,
            Title: hideTitle ? null : report.Title,
            Regulation: hideRegulation ? null : report.RegulationProfile?.Code,
            PeriodStart: hidePeriodStart ? null : report.PeriodStart,
            PeriodEnd: hidePeriodEnd ? null : report.PeriodEnd,
            GeneratedAt: hideGeneratedAt ? null : report.GeneratedAt,
            ExportedAt: hideExportedAt ? null : exportedAtUtc,
            TenantId: hideTenantId ? null : tenantId,
            Status: hideStatus ? null : "Ready",
            ReportTypeRedacted: hideReportType
        );
    }

    private static bool IsRestricted(IReadOnlySet<string> restricted, params string[] names)
    {
        if (restricted.Count == 0)
        {
            return false;
        }

        foreach (var name in names)
        {
            if (restricted.Contains(name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Redacted compliance report values ready for format-specific export rendering.
    /// </summary>
    public sealed record ProjectedComplianceReport(
        Guid? ReportId,
        string? ReportType,
        string? Title,
        string? Regulation,
        DateTime? PeriodStart,
        DateTime? PeriodEnd,
        DateTime? GeneratedAt,
        DateTime? ExportedAt,
        string? TenantId,
        string? Status,
        bool ReportTypeRedacted
    );
}
