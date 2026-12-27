using Core.Application.Common;
using Core.Application.Documents;

namespace Academy.Application.Abstractions;

/// <summary>
/// Application-layer port implemented by <c>Academy.Infrastructure</c> to build governed
/// Academy operational report datasets without duplicating query/FLS/branch-scope logic.
/// </summary>
public interface IAcademyOperationalReportDatasetBuilder
{
    Task<Result<ReportDocumentModel>> BuildAsync(
        string? dataset,
        Guid? branchId,
        Guid? programId,
        Guid? seasonId,
        string locale,
        DocumentFormat format,
        CancellationToken ct = default
    );
}

/// <summary>
/// Application-layer port implemented by <c>Academy.Infrastructure</c> to build governed
/// Academy fees &amp; receivables report datasets across all pages without silent truncation.
/// </summary>
public interface IAcademyFeesReceivableReportDatasetBuilder
{
    Task<Result<ReportDocumentModel>> BuildAsync(
        Guid? branchId,
        Guid? programId,
        Guid? offeringId,
        Guid? payerContactId,
        string? billingStatus,
        bool? overdueOnly,
        string? currencyCode,
        string locale,
        DocumentFormat format,
        CancellationToken ct = default
    );
}
