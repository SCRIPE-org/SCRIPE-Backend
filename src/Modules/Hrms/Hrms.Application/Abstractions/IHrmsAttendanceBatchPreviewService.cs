using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Abstractions;

/// <summary>
/// Evaluates attendance CSV payloads in bounded batches for legacy import-preview compatibility
/// using the Data Exchange streaming reader without duplicating CSV parsing or incurring N+1 queries.
/// </summary>
public interface IHrmsAttendanceBatchPreviewService
{
    /// <summary>
    /// Parses and batch-validates CSV attendance rows for the current actor's tenant and branch scope.
    /// </summary>
    Task<Result<CsvAttendanceImportPreviewResponse>> PreviewCsvAsync(
        string csvContent,
        string defaultTimezone = "UTC",
        CancellationToken ct = default
    );
}
