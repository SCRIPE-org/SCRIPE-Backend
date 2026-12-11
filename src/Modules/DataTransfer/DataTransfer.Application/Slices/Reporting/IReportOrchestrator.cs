using Core.Application.Common;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Application.Abstractions;

/// <summary>
/// Orchestrates catalog discovery, synchronous or queued report generation,
/// and gated artifact downloads across registered <see cref="Core.Application.Documents.IReportDatasetProvider"/> instances.
/// </summary>
public interface IReportOrchestrator
{
    /// <summary>
    /// Lists all report descriptors accessible to the caller's tenant, feature edition, and permissions.
    /// </summary>
    Task<Result<IReadOnlyList<ReportCatalogItemDto>>> GetCatalogAsync(
        CancellationToken ct = default
    );

    /// <summary>
    /// Generates a report synchronously when within configured sync row thresholds,
    /// or enqueues an asynchronous background job when above threshold or explicitly requested.
    /// </summary>
    Task<Result<GenerateReportResultDto>> GenerateReportAsync(
        GenerateReportRequestDto request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Streams a generated report artifact for a completed asynchronous report job
    /// after enforcing tenant, expiry, feature, permission, and record-scope gates.
    /// </summary>
    Task<Result<DataExchangeStreamFile>> DownloadReportJobAsync(
        Guid jobId,
        CancellationToken ct = default
    );
}
